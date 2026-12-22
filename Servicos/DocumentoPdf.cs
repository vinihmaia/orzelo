using System.Globalization;
using System.IO;
using Orzelo.Data;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Orzelo.Servicos;

// O que a pessoa escolheu na janela do PDF
public record OpcoesPdf(bool Recibo, decimal ValorRecebido, int PixPorcento, bool ComFotos);

// Os textos fixos do documento em cada idioma
public record Palavras(
    string Orcamento, string Recibo, string Para, string ValidoAte, string Servico, string Qtd, string Preco, string Total,
    string Subtotal, string Desconto, string Recebido, string Pagamento, string Fotos, string Aceite, string RecebemosDe, string Referente)
{
    public static Palavras Em(string idioma) => idioma switch
    {
        "en-US" => new("Quote", "Receipt", "To", "Valid until", "Service", "Qty", "Price", "Total", "Subtotal", "Discount",
            "Amount received", "Payment", "Photos", "Client approval", "Received from", "for the services below."),
        "es-ES" => new("Presupuesto", "Recibo", "Para", "Válido hasta", "Servicio", "Cant.", "Precio", "Total", "Subtotal", "Descuento",
            "Importe recibido", "Pago", "Fotos", "Aceptación del cliente", "Recibimos de", "por los servicios siguientes."),
        _ => new("Orçamento", "Recibo", "Para", "Válido até", "Serviço", "Qtd.", "Preço", "Total", "Subtotal", "Desconto",
            "Valor recebido", "Pagamento", "Fotos do serviço", "Aceite do cliente", "Recebemos de", "referente aos serviços abaixo.")
    };
}

// Monta o orçamento ou o recibo. O mesmo desenho serve para o PDF, para a prévia e para a impressora.
public class DocumentoPdf
{
    private const string Escuro = "#2C2C2C", Suave = "#5E5E5E", Linha = "#D1D1D1";

    private readonly Orcamento o;
    private readonly Empresa empresa;
    private readonly OpcoesPdf opcoes;
    private readonly Palavras p;
    private readonly CultureInfo cultura;
    private readonly string moeda, idioma, cor, textoNaCor;
    private readonly byte[]? logo, qr;
    private readonly List<byte[]> fotos = new();

    static DocumentoPdf()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        // Libera as fontes do Windows: o PDF usa a Segoe UI, que já vem nele
        QuestPDF.Settings.UseSystemFonts = true;
    }

    public DocumentoPdf(Orcamento orcamento, string moeda, OpcoesPdf opcoes)
    {
        o = orcamento;
        this.moeda = moeda;
        this.opcoes = opcoes;
        empresa = EmpresaRepo.Ler(Contas.IdAtual);
        idioma = Ajustes.IdiomaPdf;
        cultura = new CultureInfo(idioma);
        p = Palavras.Em(idioma);
        cor = Ajustes.Cor;
        textoNaCor = Clara(cor) ? Escuro : "#FFFFFF";

        if (LogoEmpresa.Ler(Contas.IdAtual)?.UriSource is { } arquivo) logo = File.ReadAllBytes(arquivo.LocalPath);
        if (opcoes.ComFotos && !opcoes.Recibo) fotos = FotosOrcamento.Listar(o.Id).Select(File.ReadAllBytes).ToList();
        if (CodigoPix != null) qr = Pix.QrCode(CodigoPix);
    }

    private decimal ValorPix => Math.Round(o.Total * opcoes.PixPorcento / 100, 2, MidpointRounding.AwayFromZero);

    // O "copia e cola", ou null quando não se aplica: recibo, outra moeda ou sem chave cadastrada
    public string? CodigoPix => opcoes.Recibo || opcoes.PixPorcento == 0 || moeda != "BRL" || !Ajustes.TemPix || ValorPix <= 0
        ? null
        : Pix.Codigo(Ajustes.PixChave, Ajustes.PixNome, Ajustes.PixCidade, ValorPix);

    public string Titulo => $"{(opcoes.Recibo ? p.Recibo : p.Orcamento)} {o.NumeroTexto}";

    public byte[] GerarPdf() => Montar().GeneratePdf();

    // Uma imagem por página, para mostrar na tela e para imprimir
    public List<byte[]> GerarPaginas(int qualidade) => Montar()
        .GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = qualidade }).ToList();

    // Cor clara pede letra escura em cima, e o contrário
    private static bool Clara(string hex)
    {
        int r = Convert.ToInt32(hex[1..3], 16), g = Convert.ToInt32(hex[3..5], 16), b = Convert.ToInt32(hex[5..7], 16);
        return 0.299 * r + 0.587 * g + 0.114 * b > 160;
    }

    private string Valor(decimal v) => Moedas.Texto(v, moeda, idioma);
    private string Data(DateTime d) => d.ToString("d", cultura);

    // ===================== A página =====================
    private Document Montar() => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(42);
        pagina.DefaultTextStyle(t => t.FontFamily("Segoe UI").FontSize(10).FontColor(Escuro));
        pagina.Header().Element(Cabecalho);   // repete em todas as páginas
        pagina.Content().PaddingTop(16).Element(Corpo);
        pagina.Footer().Element(Rodape);
    }));

    private void Cabecalho(IContainer c) => c.BorderBottom(2).BorderColor(cor).PaddingBottom(12).Row(linha =>
    {
        if (logo != null) linha.ConstantItem(56).Height(56).AlignMiddle().Image(logo).FitArea();
        else
        {
            string iniciais = string.Concat(empresa.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(n => char.ToUpper(n[0])));
            linha.ConstantItem(46).Height(46).Background(cor).AlignCenter().AlignMiddle()
                .Text(iniciais).FontSize(15).SemiBold().FontColor(textoNaCor);
        }

        linha.RelativeItem().PaddingLeft(12).AlignMiddle().Column(col =>
        {
            col.Item().Text(empresa.Nome).FontSize(14).SemiBold();
            Detalhe(col, empresa.Cidade, empresa.WhatsApp);
            Detalhe(col, empresa.Email, empresa.Documento);
        });

        linha.AutoItem().AlignMiddle().Column(col =>
        {
            col.Item().AlignRight().Text(Titulo).FontSize(15).SemiBold().FontColor(cor);
            var data = opcoes.Recibo ? DateTime.Today : o.EnviadoEm ?? DateTime.Today;
            col.Item().AlignRight().Text(Data(data)).FontSize(9).FontColor(Suave);
        });
    });

    private static void Detalhe(ColumnDescriptor col, params string[] partes)
    {
        string texto = string.Join(" · ", partes.Where(t => t != ""));
        if (texto != "") col.Item().Text(texto).FontSize(9).FontColor(Suave);
    }

    private void Corpo(IContainer c) => c.Column(col =>
    {
        col.Spacing(14);
        if (opcoes.Recibo) col.Item().Element(TextoRecibo);
        else
        {
            col.Item().Row(linha =>
            {
                linha.RelativeItem().Column(x =>
                {
                    x.Item().Text(p.Para).FontSize(9).FontColor(Suave);
                    x.Item().Text(o.ClienteNome).FontSize(11).SemiBold();
                });
                linha.AutoItem().Column(x =>
                {
                    x.Item().AlignRight().Text(p.ValidoAte).FontSize(9).FontColor(Suave);
                    x.Item().AlignRight().Text(Data(o.ValidoAte)).FontSize(11).SemiBold();
                });
            });
        }

        col.Item().Element(Tabela);
        col.Item().ShowEntire().Element(Totais);
        if (!opcoes.Recibo) col.Item().ShowEntire().Element(PagamentoEPix);

        if (fotos.Count > 0)
        {
            col.Item().ShowEntire().Column(x =>
            {
                x.Spacing(6);
                x.Item().Text(p.Fotos).FontSize(9).FontColor(Suave);
                x.Item().Row(linha =>
                {
                    linha.Spacing(8);
                    foreach (var foto in fotos) linha.ConstantItem(118).Height(88).Image(foto).FitArea();
                });
            });
        }

        // Assinaturas
        col.Item().ShowEntire().PaddingTop(46).Row(linha =>
        {
            linha.Spacing(28);
            linha.RelativeItem().BorderTop(0.5f).BorderColor(Suave).PaddingTop(5).Text(empresa.Nome).FontSize(9).FontColor(Suave);
            if (!opcoes.Recibo)
                linha.RelativeItem().BorderTop(0.5f).BorderColor(Suave).PaddingTop(5).Text(p.Aceite).FontSize(9).FontColor(Suave);
        });
    });

    private void TextoRecibo(IContainer c) => c.Text(t =>
    {
        t.DefaultTextStyle(x => x.FontSize(12).LineHeight(1.5f));
        t.Span($"{p.RecebemosDe} ");
        t.Span(o.ClienteNome).SemiBold();
        t.Span(" ");
        t.Span(Valor(opcoes.ValorRecebido)).SemiBold();
        if (idioma == "pt-BR" && moeda == "BRL") t.Span($" ({Extenso.Reais(opcoes.ValorRecebido)})");
        t.Span($", {p.Referente}");
    });

    private void Tabela(IContainer c) => c.Table(tabela =>
    {
        tabela.ColumnsDefinition(colunas =>
        {
            colunas.RelativeColumn();
            colunas.ConstantColumn(50);
            colunas.ConstantColumn(90);
            colunas.ConstantColumn(95);
        });
        tabela.Header(h =>   // se a lista passar para outra página, os títulos repetem
        {
            h.Cell().Element(Celula).Text(p.Servico).FontSize(9).FontColor(Suave);
            h.Cell().Element(Celula).AlignRight().Text(p.Qtd).FontSize(9).FontColor(Suave);
            h.Cell().Element(Celula).AlignRight().Text(p.Preco).FontSize(9).FontColor(Suave);
            h.Cell().Element(Celula).AlignRight().Text(p.Total).FontSize(9).FontColor(Suave);
        });
        foreach (var item in o.Itens)
        {
            tabela.Cell().Element(Celula).Text(item.Nome);
            tabela.Cell().Element(Celula).AlignRight().Text(item.Quantidade.ToString("0.##", cultura));
            tabela.Cell().Element(Celula).AlignRight().Text(Valor(item.Preco));
            tabela.Cell().Element(Celula).AlignRight().Text(Valor(item.Total));
        }
    });

    private static IContainer Celula(IContainer c) => c.BorderBottom(0.5f).BorderColor(Linha).PaddingVertical(6);

    private void Totais(IContainer c) => c.AlignRight().Width(250).Column(col =>
    {
        col.Spacing(4);
        if (o.ValorDesconto > 0)
        {
            LinhaValor(col, p.Subtotal, Valor(o.Subtotal));
            LinhaValor(col, p.Desconto, "- " + Valor(o.ValorDesconto));
        }
        if (opcoes.Recibo) LinhaValor(col, p.Total, Valor(o.Total));

        col.Item().PaddingTop(3).Background(cor).PaddingVertical(7).PaddingHorizontal(9).Row(linha =>
        {
            linha.RelativeItem().Text(opcoes.Recibo ? p.Recebido : p.Total).FontSize(12).SemiBold().FontColor(textoNaCor);
            linha.AutoItem().Text(Valor(opcoes.Recibo ? opcoes.ValorRecebido : o.Total)).FontSize(12).SemiBold().FontColor(textoNaCor);
        });
    });

    private static void LinhaValor(ColumnDescriptor col, string nome, string valor) => col.Item().Row(linha =>
    {
        linha.RelativeItem().Text(nome).FontColor(Suave);
        linha.AutoItem().Text(valor);
    });

    private void PagamentoEPix(IContainer c) => c.Row(linha =>
    {
        linha.RelativeItem().Column(col =>
        {
            if (o.Pagamento == "") return;
            col.Item().Text(p.Pagamento).FontSize(9).FontColor(Suave);
            col.Item().Text(o.Pagamento);
        });
        if (qr is null) return;
        linha.ConstantItem(96).Height(96).Image(qr).FitArea();
        linha.ConstantItem(150).PaddingLeft(10).AlignMiddle().Column(col =>
        {
            col.Item().Text("Pague com Pix").SemiBold();
            col.Item().Text(Valor(ValorPix)).FontSize(12).SemiBold().FontColor(cor);
            col.Item().Text(Ajustes.PixNome).FontSize(9).FontColor(Suave);
            col.Item().Text($"Chave: {Ajustes.PixChave}").FontSize(9).FontColor(Suave);
        });
    });

    private void Rodape(IContainer c) => c.PaddingTop(8).AlignCenter().Text(t =>
    {
        t.DefaultTextStyle(x => x.FontSize(8).FontColor(Suave));
        t.Span($"{Titulo}  ·  ");
        t.CurrentPageNumber();
        t.Span("/");
        t.TotalPages();
        t.Span("  ·  Feito com Orzelo");
    });
}