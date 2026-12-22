using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class JanelaPdf : Window
{
    private readonly Orcamento orcamento;
    private readonly string moeda;
    private bool carregando = true;
    private int pedido;   // se a pessoa mudar várias opções rápido, só a última prévia aparece

    // A lista precisa ser atualizada ao fechar?
    public bool Alterou { get; private set; }

    public JanelaPdf(Orcamento orcamento, string moeda)
    {
        InitializeComponent();
        this.orcamento = orcamento;
        this.moeda = moeda;
        Tema.Aplicar(this);
        Title = $"Orçamento {orcamento.NumeroTexto}, {orcamento.ClienteNome}";

        bool aprovado = orcamento.Status == "Aprovado";
        TipoRecibo.IsEnabled = aprovado;
        AvisoRecibo.Visibility = Ver(!aprovado);
        RotuloRecebido.Text = moeda == "BRL" ? "Valor recebido (R$)" : "Valor recebido";
        TxtRecebido.Text = Dinheiro.Campo(orcamento.Total);

        bool podePix = moeda == "BRL" && Ajustes.TemPix;
        Porcentos.Visibility = Ver(podePix);
        PixTotal.IsChecked = podePix;
        SemPix.IsChecked = !podePix;
        AvisoPix.Text = podePix ? "" : moeda != "BRL"
            ? "O Pix só funciona em reais."
            : "Cadastre sua chave em \"Minha empresa\" para usar.";
        OpcoesFotos.Visibility = Ver(FotosOrcamento.Listar(orcamento.Id).Count > 0);

        carregando = false;
        Loaded += (s, e) => Atualizar();
    }

    private static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

    private void Opcao_Click(object sender, RoutedEventArgs e) => Atualizar();

    private void Recebido_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!carregando) Atualizar();
    }

    // Junta as opções da tela. Devolve null (e mostra o motivo) se algo estiver errado.
    private DocumentoPdf? Montar()
    {
        bool recibo = TipoRecibo.IsChecked == true;
        decimal recebido = 0;
        if (recibo && (!Dinheiro.Ler(TxtRecebido.Text, out recebido) || recebido <= 0 || recebido > orcamento.Total))
        {
            Escrever($"O valor recebido precisa ser de 0,01 até {Moedas.Texto(orcamento.Total, moeda)}.", "Erro");
            return null;
        }
        int porcento = int.Parse((string)Porcentos.Children.OfType<RadioButton>().First(r => r.IsChecked == true).Tag);
        return new DocumentoPdf(orcamento, moeda, new OpcoesPdf(recibo, recebido, porcento, ComFotos.IsChecked == true));
    }

    private async void Atualizar()
    {
        bool recibo = TipoRecibo.IsChecked == true;
        OpcoesRecibo.Visibility = Ver(recibo);
        OpcoesPix.Visibility = Ver(!recibo);
        Mensagem.Text = "";

        int este = ++pedido;
        try
        {
            var documento = Montar();
            if (documento is null) return;
            BtnCopiarPix.Visibility = Ver(documento.CodigoPix != null);
            var paginas = await Task.Run(() => documento.GerarPaginas(144));
            if (este == pedido) Paginas.ItemsSource = paginas.Select(Abrir).ToList();
        }
        catch (Exception ex) { App.MostrarErro(ex); }
    }

    private static BitmapImage Abrir(byte[] png)
    {
        var imagem = new BitmapImage();
        imagem.BeginInit();
        imagem.CacheOption = BitmapCacheOption.OnLoad;
        imagem.StreamSource = new MemoryStream(png);
        imagem.EndInit();
        return imagem;
    }

    // ===================== Salvar como PDF =====================
    private async void Salvar_Click(object sender, RoutedEventArgs e)
    {
        if (Montar() is not { } documento) return;
        string nome = $"{documento.Titulo} {orcamento.ClienteNome}";
        foreach (char ruim in Path.GetInvalidFileNameChars()) nome = nome.Replace(ruim, ' ');

        var dialogo = new SaveFileDialog { Title = "Salvar como PDF", Filter = "PDF (*.pdf)|*.pdf", FileName = nome.Trim() + ".pdf" };
        if (dialogo.ShowDialog(this) != true) return;

        try
        {
            PerguntarEnviado();   // antes de gerar, porque a validade começa a contar no envio
            documento = Montar()!;
            byte[] pdf = await Task.Run(documento.GerarPdf);
            File.WriteAllBytes(dialogo.FileName, pdf);
            Escrever("PDF salvo!", "Sucesso");
        }
        catch (IOException)
        {
            Escrever("Não consegui salvar. Se esse PDF estiver aberto, feche e tente de novo.", "Erro");
            return;
        }
        catch (Exception ex)
        {
            App.MostrarErro(ex);
            return;
        }

        try { Process.Start(new ProcessStartInfo { FileName = dialogo.FileName, UseShellExecute = true }); }
        catch { Escrever("PDF salvo! Só não encontrei um programa para abrir.", "Sucesso"); }
    }

    // ===================== Imprimir =====================
    private async void Imprimir_Click(object sender, RoutedEventArgs e)
    {
        if (Montar() is null) return;
        var dialogo = new PrintDialog();
        if (dialogo.ShowDialog() != true) return;

        try
        {
            PerguntarEnviado();
            var documento = Montar()!;
            Escrever("Preparando a impressão...", "TextoSuave");
            var imagens = await Task.Run(() => documento.GerarPaginas(300));   // 300 = qualidade de impressora

            double largura = dialogo.PrintableAreaWidth, altura = dialogo.PrintableAreaHeight;
            var folhas = new FixedDocument();
            folhas.DocumentPaginator.PageSize = new Size(largura, altura);
            foreach (var png in imagens)
            {
                var folha = new FixedPage { Width = largura, Height = altura };
                folha.Children.Add(new Image { Source = Abrir(png), Width = largura, Height = altura, Stretch = Stretch.Uniform });
                folhas.Pages.Add(new PageContent { Child = folha });
            }
            dialogo.PrintDocument(folhas.DocumentPaginator, documento.Titulo);
            Escrever("Enviado para a impressora.", "Sucesso");
        }
        catch (Exception ex) { App.MostrarErro(ex); }
    }

    // Rascunho que vai para o cliente: oferece marcar como enviado
    private void PerguntarEnviado()
    {
        if (orcamento.Status != "Rascunho") return;
        var resposta = MessageBox.Show(this,
            $"Este orçamento ainda é um rascunho. Marcar como enviado?\n\nA validade de {orcamento.ValidadeDias} dias começa a contar hoje.",
            "Orzelo", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (resposta != MessageBoxResult.Yes) return;

        orcamento.Status = "Enviado";
        orcamento.EnviadoEm = DateTime.Today;
        orcamento.ValidoAte = DateTime.Today.AddDays(orcamento.ValidadeDias);
        OrcamentoRepo.Salvar(Contas.IdAtual, orcamento);
        Alterou = true;
        Atualizar();
    }

    private void CopiarPix_Click(object sender, RoutedEventArgs e)
    {
        if (Montar()?.CodigoPix is not { } codigo) return;
        try
        {
            Clipboard.SetText(codigo);
            Escrever("Copiado! É só colar na conversa com o cliente.", "Sucesso");
        }
        catch { Escrever("Não consegui copiar. Tente de novo.", "Erro"); }
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}