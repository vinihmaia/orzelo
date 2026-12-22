using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Um botão de escolher: trabalho, cliente ou orçamento
public record OpcaoFacil(string Titulo, string Detalhe, object Valor, bool Escolhido = false)
{
    public Visibility VerDetalhe => Detalhe == "" ? Visibility.Collapsed : Visibility.Visible;
}

public record LinhaConfere(string Texto, string Valor);

// Um serviço na lista, com o preço e o + e −
public class LinhaFacil : INotifyPropertyChanged
{
    private decimal quantidade;
    private string preco = "";

    public string Nome { get; init; } = "";
    public string Unidade { get; init; } = "serviço";
    public decimal Custo { get; init; }
    public string PrecoInicial { init => preco = value; }

    public decimal Quantidade { get => quantidade; set { quantidade = Math.Max(0, value); Avisar(); } }
    public string QuantidadeTexto => quantidade.ToString("0.##", new CultureInfo("pt-BR"));
    public decimal Valor => Dinheiro.Ler(preco, out decimal p) ? p : 0;

    // Quem escreve o preço quer usar o serviço: a quantidade vai para 1 sozinha
    public string Preco
    {
        get => preco;
        set
        {
            preco = value;
            if (quantidade == 0 && Valor > 0) quantidade = 1;
            Avisar();
        }
    }

    public ItemOrcamento ParaItem() => new() { Nome = Nome, Unidade = Unidade, Custo = Custo, Quantidade = Quantidade, Preco = Valor };

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Mudou;

    private void Avisar()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuantidadeTexto)));
        Mudou?.Invoke();
    }
}

// O modo fácil: uma pergunta por tela, usando os mesmos dados do modo completo
public partial class TelaFacil : UserControl
{
    private enum Etapa { Inicio, Ramo, Cliente, Servicos, Conferir, Pronto, Lista, Receber }

    private const string ChaveAberto = "FacilAberto";   // guarda qual orçamento ficou pela metade

    private readonly long conta = Contas.IdAtual;
    private readonly Action modoCompleto, sair;
    private readonly ObservableCollection<LinhaFacil> linhas = new();

    private Etapa etapa;
    private Orcamento orc = new();
    private string moeda = "BRL", ramo = "";
    private long clienteId;
    private decimal valorRecibo;      // zero = orçamento; maior que zero = recibo
    private bool trocandoRamo, listaReceber, acabouDeSalvar, preenchendo;

    private List<Orcamento> orcamentos = new();
    private List<Cliente> clientes = new();
    private Dictionary<long, string> moedas = new();
    private ILookup<long, decimal> pagos = Array.Empty<Recebimento>().ToLookup(r => r.OrcamentoId, r => r.Valor);

    public TelaFacil(Action modoCompleto, Action sair)
    {
        InitializeComponent();
        this.modoCompleto = modoCompleto;
        this.sair = sair;
        ListaServicos.ItemsSource = linhas;
        Ir(Etapa.Inicio);
    }

    private static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;
    private string Valor(decimal v) => Moedas.Texto(v, moeda);
    private string MoedaDe(Orcamento o) => moedas.GetValueOrDefault(o.Id, "BRL");
    private decimal Falta(Orcamento o) => Math.Max(0, o.Total - pagos[o.Id].Sum());

    private void Carregar()
    {
        orcamentos = OrcamentoRepo.Listar(conta);
        moedas = MoedaRepo.Ler(conta, Ajustes.Moeda);
        pagos = RecebimentoRepo.Listar(conta).ToLookup(r => r.OrcamentoId, r => r.Valor);
        clientes = ClienteRepo.Listar(conta);
    }

    // ===================== Trocar de tela =====================
    private void Ir(Etapa nova)
    {
        etapa = nova;
        PInicio.Visibility = Ver(nova == Etapa.Inicio);
        PRamo.Visibility = Ver(nova == Etapa.Ramo);
        PCliente.Visibility = Ver(nova == Etapa.Cliente);
        PServicos.Visibility = Ver(nova == Etapa.Servicos);
        PConferir.Visibility = Ver(nova == Etapa.Conferir);
        PPronto.Visibility = Ver(nova == Etapa.Pronto);
        PLista.Visibility = Ver(nova == Etapa.Lista);
        PReceber.Visibility = Ver(nova == Etapa.Receber);

        int passo = nova switch { Etapa.Cliente => 1, Etapa.Servicos => 2, Etapa.Conferir => 3, _ => 0 };
        Progresso.Visibility = Ver(passo > 0);
        TxtPasso.Text = $"Passo {passo} de 3";
        int parte = 0;
        foreach (var pedaco in Barra.Children.OfType<Border>())
            pedaco.SetResourceReference(Border.BackgroundProperty, ++parte <= passo ? "Destaque" : "Borda");

        BtnVoltar.Visibility = Ver(nova != Etapa.Inicio);
        BtnVoltar.Content = nova == Etapa.Pronto ? "Voltar ao início" : "Voltar";
        string seguir = nova switch
        {
            Etapa.Ramo or Etapa.Cliente or Etapa.Servicos => "Continuar",
            Etapa.Conferir => "Está certo, salvar",
            Etapa.Receber => "Confirmar",
            _ => ""
        };
        BtnSeguir.Content = seguir;
        BtnSeguir.Visibility = Ver(seguir != "");
        TxtTotal.Visibility = Ver(nova is Etapa.Servicos or Etapa.Conferir);
        Mensagem.Text = "";
        Rolagem.ScrollToTop();

        switch (nova)
        {
            case Etapa.Inicio: PrepararInicio(); break;
            case Etapa.Ramo: PrepararRamo(); break;
            case Etapa.Cliente: PrepararCliente(); break;
            case Etapa.Servicos: PrepararServicos(); break;
            case Etapa.Conferir: PrepararConferir(); break;
            case Etapa.Pronto: PrepararPronto(); break;
            case Etapa.Lista: PrepararLista(); break;
            case Etapa.Receber: PrepararReceber(); break;
        }
    }

    private void Titulo(string titulo, string dica = "")
    {
        TxtTitulo.Text = titulo;
        TxtDica.Text = dica;
        TxtDica.Visibility = Ver(dica != "");
    }

    // Espera a tela aparecer para colocar o cursor no campo
    private void Focar(Control campo) => Dispatcher.InvokeAsync(() => campo.Focus(), DispatcherPriority.Input);

    private void Voltar_Click(object sender, RoutedEventArgs e)
    {
        switch (etapa)
        {
            case Etapa.Ramo: Ir(trocandoRamo ? Etapa.Servicos : Etapa.Inicio); break;
            case Etapa.Servicos: GuardarRascunho(); Ir(Etapa.Cliente); break;
            case Etapa.Conferir: Ir(Etapa.Servicos); break;
            case Etapa.Receber: Ir(Etapa.Lista); break;
            default: Ir(Etapa.Inicio); break;
        }
    }

    private void Seguir_Click(object sender, RoutedEventArgs e)
    {
        switch (etapa)
        {
            case Etapa.Ramo: SalvarRamo(); break;
            case Etapa.Cliente: SalvarCliente(); break;
            case Etapa.Servicos: SalvarServicos(); break;
            case Etapa.Conferir: Finalizar(); break;
            case Etapa.Receber: SalvarPagamento(); break;
        }
    }

    // Tocou em um trabalho, um cliente ou um orçamento
    private void Opcao_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: OpcaoFacil opcao }) return;
        switch (opcao.Valor)
        {
            case string nome:
                ramo = nome;
                Mensagem.Text = "";
                MostrarRamos();
                break;
            case Cliente c:
                clienteId = c.Id;
                Preencher(c.Nome, c.WhatsApp);
                Mensagem.Text = "";
                MostrarClientes();
                break;
            case Orcamento o when listaReceber:
                orc = o;
                moeda = MoedaDe(o);
                Ir(Etapa.Receber);
                break;
            case Orcamento o when o.Status == "Rascunho":
                Abrir(o);
                Ir(Etapa.Servicos);
                break;
            case Orcamento o:
                orc = o;
                moeda = MoedaDe(o);
                valorRecibo = 0;
                acabouDeSalvar = false;
                Ir(Etapa.Pronto);
                break;
        }
    }

    // ===================== Início =====================
    private void PrepararInicio()
    {
        Carregar();
        Titulo($"Olá, {Contas.UsuarioAtual}! O que você quer fazer?");
        var aberto = Aberto();
        BtnContinuar.Visibility = Ver(aberto != null);
        BtnContinuar.Content = aberto is null ? "" : $"Continuar o orçamento de {aberto.ClienteNome}";
        BtnNovo.Style = (Style)FindResource(aberto is null ? "BotaoIconeAzul" : "BotaoIcone");
    }

    private Orcamento? Aberto() =>
        long.TryParse(PreferenciaRepo.Ler(conta, ChaveAberto, ""), out long id)
            ? orcamentos.FirstOrDefault(o => o.Id == id && o.Status == "Rascunho")
            : null;

    private void Novo_Click(object sender, RoutedEventArgs e)
    {
        // O que ficou pela metade continua na lista; só some se estava vazio
        if (Aberto() is { } antigo && antigo.Itens.Count == 0) OrcamentoRepo.Excluir(conta, antigo.Id);
        PreferenciaRepo.Salvar(conta, ChaveAberto, "");

        int dias = Condicoes.Validade(conta);
        orc = new Orcamento { ValidadeDias = dias, ValidoAte = DateTime.Today.AddDays(dias), Pagamento = Condicoes.Pagamento(conta) };
        moeda = Ajustes.Moeda;
        valorRecibo = 0;
        clienteId = 0;
        Preencher("", "");
        linhas.Clear();
        trocandoRamo = false;

        var empresa = EmpresaRepo.Ler(conta);
        Ir(empresa.Ramo == "" || empresa.Nome == "" ? Etapa.Ramo : Etapa.Cliente);
    }

    private void Continuar_Click(object sender, RoutedEventArgs e)
    {
        if (Aberto() is not { } o) return;
        Abrir(o);
        Ir(Etapa.Servicos);
    }

    private void VerLista_Click(object sender, RoutedEventArgs e) => AbrirLista(false);
    private void Recebi_Click(object sender, RoutedEventArgs e) => AbrirLista(true);
    private void Completo_Click(object sender, RoutedEventArgs e) => modoCompleto();
    private void Sair_Click(object sender, RoutedEventArgs e) => sair();

    // Coloca um orçamento que já existe nas telas
    private void Abrir(Orcamento o)
    {
        orc = o;
        moeda = MoedaDe(o);
        valorRecibo = 0;
        clienteId = o.ClienteId;
        Preencher(o.ClienteNome, clientes.FirstOrDefault(c => c.Id == o.ClienteId)?.WhatsApp ?? "");
        linhas.Clear();
        foreach (var i in o.Itens)
        {
            linhas.Add(new LinhaFacil
            {
                Nome = i.Nome, Unidade = i.Unidade, Custo = i.Custo, Quantidade = i.Quantidade, PrecoInicial = Dinheiro.Campo(i.Preco)
            });
        }
    }

    // Salva o que está pela metade. Um orçamento já entregue só muda no "Está certo, salvar".
    private void GuardarRascunho()
    {
        if (orc.Status != "Rascunho") return;
        orc.Itens = ParaItens();
        OrcamentoRepo.Salvar(conta, orc);
        PreferenciaRepo.Salvar(conta, ChaveAberto, orc.Id.ToString());
    }

    // ===================== Trabalho (ramo) =====================
    private void PrepararRamo()
    {
        Titulo("Qual é o seu trabalho?", trocandoRamo ? "" : "Só pergunto na primeira vez.");
        var empresa = EmpresaRepo.Ler(conta);
        ramo = empresa.Ramo;
        CampoComercio.Visibility = Ver(empresa.Nome == "");
        TxtRamo.Text = "";
        MostrarRamos();
        Focar(empresa.Nome == "" ? TxtComercio : TxtRamo);
    }

    private void TxtRamo_TextChanged(object sender, TextChangedEventArgs e)
    {
        Mensagem.Text = "";
        MostrarRamos();
    }

    private void MostrarRamos()
    {
        string texto = TxtRamo.Text.Trim();
        var achados = BuscaFacil.Ramos(texto);
        if (texto == "")
        {
            TxtAchei.Text = "Ou toque em um dos mais comuns:";
            if (ramo != "" && !achados.Contains(ramo)) achados.Insert(0, ramo);
        }
        else TxtAchei.Text = achados.Count > 0 ? "Toque no seu:" : "Não achei na lista. Pode usar assim mesmo:";

        ListaRamos.ItemsSource = achados.Count > 0
            ? achados.Select(r => new OpcaoFacil(r, "", r, r == ramo)).ToList()
            : new List<OpcaoFacil> { new($"Usar \"{texto}\"", "", texto, texto == ramo) };
    }

    private void SalvarRamo()
    {
        var empresa = EmpresaRepo.Ler(conta);
        if (empresa.Nome == "" && TxtComercio.Text.Trim() == "") { Erro("Escreva o nome do seu comércio, ou o seu nome.", TxtComercio); return; }
        if (ramo == "") { Erro("Toque no seu trabalho para continuar.", TxtRamo); return; }

        if (empresa.Nome == "") empresa.Nome = TxtComercio.Text.Trim();
        empresa.Ramo = ramo;
        EmpresaRepo.Salvar(conta, empresa);
        Ir(trocandoRamo ? Etapa.Servicos : Etapa.Cliente);
    }

    private void TrocarRamo_Click(object sender, RoutedEventArgs e)
    {
        trocandoRamo = true;
        Ir(Etapa.Ramo);
    }

    // ===================== Cliente =====================
    private void PrepararCliente()
    {
        Titulo("Para quem é o orçamento?");
        clientes = ClienteRepo.Listar(conta);
        MostrarClientes();
        Focar(TxtCliente);
    }

    // Preenche sem o programa achar que foi a pessoa digitando
    private void Preencher(string nome, string whats)
    {
        preenchendo = true;
        TxtCliente.Text = nome;
        TxtWhats.Text = whats;
        preenchendo = false;
    }

    private void TxtCliente_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (preenchendo) return;
        clienteId = 0;   // mudou o nome: pode ser outra pessoa
        Mensagem.Text = "";
        MostrarClientes();
    }

    private void MostrarClientes()
    {
        // Os que pediram orçamento há menos tempo vêm primeiro
        var recentes = orcamentos.Select(o => o.ClienteId).Distinct().ToList();
        int Ordem(Cliente c) => recentes.IndexOf(c.Id) is var i && i >= 0 ? i : int.MaxValue;

        var achados = clientes.Where(c => BuscaFacil.Bate(c.Nome, TxtCliente.Text)).OrderBy(Ordem).Take(4)
            .Select(c => new OpcaoFacil(c.Nome, c.WhatsApp, c, c.Id == clienteId)).ToList();
        ListaClientes.ItemsSource = achados;
        TxtClientes.Visibility = Ver(achados.Count > 0);
    }

    private void TxtWhats_LostFocus(object sender, RoutedEventArgs e) => TxtWhats.Text = Formatos.Telefone(TxtWhats.Text);

    private void SalvarCliente()
    {
        string nome = TxtCliente.Text.Trim(), whats = Formatos.Telefone(TxtWhats.Text);
        if (nome == "") { Erro("Escreva o nome do cliente.", TxtCliente); return; }
        if (!Formatos.TelefoneValido(whats)) { Erro("Escreva o WhatsApp com DDD. Exemplo: (11) 90000-0000", TxtWhats); return; }

        var c = clientes.FirstOrDefault(x => x.Id == clienteId)
                ?? clientes.FirstOrDefault(x => x.WhatsApp == whats && x.Nome.Equals(nome, StringComparison.CurrentCultureIgnoreCase));
        if (c is null || c.WhatsApp != whats)   // cliente novo, ou trocou de número
        {
            string nomeFinal = c?.Nome ?? nome;
            ClienteRepo.Salvar(conta, new Cliente
            {
                Id = c?.Id ?? 0, Nome = nomeFinal, WhatsApp = whats, Email = c?.Email ?? "", Endereco = c?.Endereco ?? ""
            });
            clientes = ClienteRepo.Listar(conta);
            c = clientes.First(x => x.Nome == nomeFinal && x.WhatsApp == whats);
        }

        clienteId = c.Id;
        orc.ClienteId = c.Id;
        orc.ClienteNome = c.Nome;
        GuardarRascunho();
        Ir(Etapa.Servicos);
    }

    // ===================== Serviços =====================
    private void PrepararServicos()
    {
        Titulo("O que você vai fazer?", "Escreva o preço e use o + para colocar mais.");
        string trabalho = EmpresaRepo.Ler(conta).Ramo;
        TxtRamoAtual.Text = trabalho == "" ? "Escolha seu trabalho para ver serviços prontos." : $"Seu trabalho: {trabalho}";

        // Primeiro os escolhidos, depois os cadastrados e por fim as sugestões do trabalho
        var escolhidos = linhas.Where(l => l.Quantidade > 0).ToList();
        var nomes = new HashSet<string>(escolhidos.Select(l => l.Nome), StringComparer.CurrentCultureIgnoreCase);
        linhas.Clear();
        foreach (var l in escolhidos) AdicionarLinha(l);
        foreach (var s in ServicoRepo.Listar(conta))
            if (nomes.Add(s.Nome))
                AdicionarLinha(new LinhaFacil { Nome = s.Nome, Unidade = s.Unidade, Custo = s.Custo, PrecoInicial = Dinheiro.Campo(s.Preco) });
        foreach (var nome in ServicosProntos.Para(trabalho))
            if (nomes.Add(nome)) AdicionarLinha(new LinhaFacil { Nome = nome });
        Somar();
    }

    private void AdicionarLinha(LinhaFacil linha)
    {
        linha.Mudou -= Somar;   // evita contar duas vezes a mesma linha
        linha.Mudou += Somar;
        linhas.Add(linha);
    }

    private List<ItemOrcamento> ParaItens() => linhas.Where(l => l.Quantidade > 0).Select(l => l.ParaItem()).ToList();

    private void Somar()
    {
        Mensagem.Text = "";
        var conta = new Orcamento { DescontoTipo = orc.DescontoTipo, Desconto = orc.Desconto, Itens = ParaItens() };
        TxtTotal.Text = $"Total: {Valor(conta.Total)}";
    }

    private void Mais_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LinhaFacil l }) l.Quantidade++;
    }

    private void Menos_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LinhaFacil l }) l.Quantidade--;
    }

    private void Outro_Click(object sender, RoutedEventArgs e)
    {
        if (TxtOutro.Text.Trim() == "") { Erro("Escreva o nome do serviço.", TxtOutro); return; }
        ColocarOutro();
        Escrever("Colocado no começo da lista. Agora escreva o preço.", "Sucesso");
    }

    private void ColocarOutro()
    {
        string nome = TxtOutro.Text.Trim();
        TxtOutro.Text = "";
        var igual = linhas.FirstOrDefault(l => l.Nome.Equals(nome, StringComparison.CurrentCultureIgnoreCase));
        if (igual != null)
        {
            if (igual.Quantidade == 0) igual.Quantidade = 1;
            linhas.Move(linhas.IndexOf(igual), 0);
        }
        else
        {
            var nova = new LinhaFacil { Nome = nome, Quantidade = 1 };
            nova.Mudou += Somar;
            linhas.Insert(0, nova);
        }
        Somar();
        Rolagem.ScrollToTop();
    }

    private void SalvarServicos()
    {
        if (TxtOutro.Text.Trim() != "") ColocarOutro();   // escreveu e esqueceu de tocar em "Colocar"
        var escolhidos = linhas.Where(l => l.Quantidade > 0).ToList();
        if (escolhidos.Count == 0) { Erro("Toque no + de um serviço para continuar."); return; }
        if (escolhidos.FirstOrDefault(l => l.Valor <= 0) is { } semPreco) { Erro($"Escreva o preço de: {semPreco.Nome}"); return; }

        // Guarda os serviços novos, para o preço já vir pronto na próxima vez
        var cadastrados = ServicoRepo.Listar(conta).Select(s => s.Nome).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        foreach (var l in escolhidos)
            if (cadastrados.Add(l.Nome)) ServicoRepo.Salvar(conta, new Servico { Nome = l.Nome, Unidade = l.Unidade, Preco = l.Valor });

        GuardarRascunho();
        Ir(Etapa.Conferir);
    }

    // ===================== Conferir =====================
    private void PrepararConferir()
    {
        Titulo("Está tudo certo?");
        TxtConfereCliente.Text = orc.ClienteNome;
        ListaConfere.ItemsSource = linhas.Where(l => l.Quantidade > 0)
            .Select(l => new LinhaConfere($"{l.QuantidadeTexto} × {l.Nome}", Valor(l.ParaItem().Total))).ToList();
        Somar();
    }

    private void MudarCliente_Click(object sender, RoutedEventArgs e) => Ir(Etapa.Cliente);
    private void MudarServicos_Click(object sender, RoutedEventArgs e) => Ir(Etapa.Servicos);

    private void Finalizar()
    {
        orc.Itens = ParaItens();
        orc.Status = "Enviado";   // pronto para entregar: a validade começa a contar hoje
        orc.EnviadoEm = DateTime.Today;
        orc.RespondidoEm = null;
        orc.ValidoAte = DateTime.Today.AddDays(orc.ValidadeDias);
        OrcamentoRepo.Salvar(conta, orc);
        PreferenciaRepo.Salvar(conta, ChaveAberto, "");
        valorRecibo = 0;
        acabouDeSalvar = true;
        Ir(Etapa.Pronto);
    }

    // ===================== Pronto: imprimir, WhatsApp e PDF =====================
    private void PrepararPronto()
    {
        bool recibo = valorRecibo > 0;
        Titulo("E agora?", orc.Situacao == "Vencido" ? "O prazo deste orçamento já passou. Toque em \"Mudar\" para renovar." : "");
        TxtPronto.Text = recibo
            ? $"Pagamento salvo! {orc.ClienteNome} pagou {Valor(valorRecibo)}. Você pode entregar o recibo."
            : (acabouDeSalvar ? "Salvo! " : "") + $"Orçamento {orc.NumeroTexto} de {orc.ClienteNome}: {Valor(orc.Total)}.";
        BtnImprimir.Content = recibo ? "Imprimir o recibo" : "Imprimir";
        BtnMudar.Visibility = Ver(!recibo && orc.Status != "Aprovado");
    }

    private DocumentoPdf Documento()
    {
        int pix = orc.Pagamento.Contains("50%") ? 50 : 100;   // o QR Code acompanha o combinado
        return new DocumentoPdf(orc, moeda, new OpcoesPdf(valorRecibo > 0, valorRecibo, pix, true));
    }

    private async void Imprimir_Click(object sender, RoutedEventArgs e)
    {
        BtnImprimir.IsEnabled = false;
        try
        {
            if (await Impressao.Imprimir(Documento())) Escrever("Enviado para a impressora.", "Sucesso");
        }
        catch (Exception ex) { App.MostrarErro(ex); }
        finally { BtnImprimir.IsEnabled = true; }
    }

    // Vai direto para Documentos > Orçamentos, sem perguntar pasta
    private async void GuardarPdf_Click(object sender, RoutedEventArgs e)
    {
        BtnGuardar.IsEnabled = false;
        try
        {
            var documento = Documento();
            string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Orçamentos");
            Directory.CreateDirectory(pasta);
            string nome = $"{documento.Titulo} {orc.ClienteNome}";
            foreach (char ruim in Path.GetInvalidFileNameChars()) nome = nome.Replace(ruim, ' ');
            nome = nome.Trim();

            // O orçamento atualiza o arquivo dele; cada recibo ganha um arquivo próprio
            string arquivo = Path.Combine(pasta, nome + ".pdf");
            for (int n = 2; valorRecibo > 0 && File.Exists(arquivo); n++) arquivo = Path.Combine(pasta, $"{nome} {n}.pdf");

            byte[] pdf = await Task.Run(() => documento.GerarPdf());
            File.WriteAllBytes(arquivo, pdf);
            Escrever("Guardado em Documentos, na pasta Orçamentos.", "Sucesso");
            AbrirNoWindows(arquivo);
        }
        catch (IOException) { Escrever("Não consegui guardar. Se esse PDF estiver aberto, feche e tente de novo.", "Erro"); }
        catch (Exception ex) { App.MostrarErro(ex); }
        finally { BtnGuardar.IsEnabled = true; }
    }

    // Abre a conversa com tudo escrito. Quem envia é sempre a pessoa.
    private void WhatsApp_Click(object sender, RoutedEventArgs e)
    {
        string numero = new((ClienteRepo.Listar(conta).FirstOrDefault(c => c.Id == orc.ClienteId)?.WhatsApp ?? "").Where(char.IsAsciiDigit).ToArray());
        if (numero.Length is 10 or 11) numero = "55" + numero;
        if (numero.Length < 12) { Escrever("Este cliente está sem WhatsApp cadastrado.", "Erro"); return; }

        string empresa = EmpresaRepo.Ler(conta).Nome;
        string curto = valorRecibo > 0
            ? $"Olá, {orc.ClienteNome}! Recebi {Valor(valorRecibo)} do orçamento {orc.NumeroTexto}. Obrigado!\n{empresa}"
            : $"Olá, {orc.ClienteNome}! Seu orçamento {orc.NumeroTexto} ficou em {Valor(orc.Total)}, válido até {orc.ValidoAte:dd/MM/yyyy}.\n{empresa}";
        string completo = valorRecibo > 0 ? curto
            : $"Olá, {orc.ClienteNome}! Segue o seu orçamento {orc.NumeroTexto}:\n\n"
              + string.Join("\n", orc.Itens.Select(i => $"• {i.Quantidade:0.##} × {i.Nome}: {Valor(i.Total)}"))
              + $"\n\nTotal: {Valor(orc.Total)}\nPagamento: {orc.Pagamento}\nVálido até {orc.ValidoAte:dd/MM/yyyy}\n\n{empresa}";

        string link = $"https://wa.me/{numero}?text={Uri.EscapeDataString(completo)}";
        if (link.Length > 1900) link = $"https://wa.me/{numero}?text={Uri.EscapeDataString(curto)}";   // o Windows não abre links enormes
        Escrever(AbrirNoWindows(link) ? "Confira a mensagem no WhatsApp e toque em enviar." : "Não consegui abrir o WhatsApp.", "TextoSuave");
    }

    private static bool AbrirNoWindows(string oque)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = oque, UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }

    private void Mudar_Click(object sender, RoutedEventArgs e)
    {
        Abrir(orc);
        Ir(Etapa.Servicos);
    }

    // ===================== Lista =====================
    private void AbrirLista(bool receber)
    {
        listaReceber = receber;
        TxtProcurar.Text = "";
        Ir(Etapa.Lista);
    }

    private void PrepararLista()
    {
        Carregar();
        Titulo(listaReceber ? "Quem pagou?" : "Orçamentos que você já fez");
        MostrarLista();
        Focar(TxtProcurar);
    }

    private void TxtProcurar_TextChanged(object sender, TextChangedEventArgs e) => MostrarLista();

    private void MostrarLista()
    {
        var todos = orcamentos.Where(o => !listaReceber || (o.Status is "Enviado" or "Aprovado" && Falta(o) > 0)).ToList();
        var achados = todos.Where(o => BuscaFacil.Bate(o.ClienteNome, TxtProcurar.Text)).Take(40).ToList();
        ListaOrcamentos.ItemsSource = achados.Select(o => new OpcaoFacil(o.ClienteNome, Resumo(o), o)).ToList();
        TxtLista.Text = achados.Count > 0 ? "Toque em um:" : todos.Count > 0 ? "Não achei esse nome."
            : listaReceber ? "Nenhum orçamento esperando pagamento." : "Você ainda não fez nenhum orçamento.";
    }

    private string Resumo(Orcamento o)
    {
        string dinheiro = listaReceber ? $"falta {Moedas.Texto(Falta(o), MoedaDe(o))}" : Moedas.Texto(o.Total, MoedaDe(o));
        string situacao = o.Situacao switch
        {
            "Rascunho" => "não terminado", "Enviado" => "esperando resposta", "Aprovado" => "aceito",
            "Recusado" => "não aceito", _ => "passou do prazo"
        };
        return $"{o.NumeroTexto} · {dinheiro} · {situacao}";
    }

    // ===================== Recebi um pagamento =====================
    private void PrepararReceber()
    {
        decimal falta = Falta(orc);
        Titulo($"Pagamento de {orc.ClienteNome}", $"Falta receber {Valor(falta)}.");
        // Sugere a entrada quando o combinado foi 50%
        bool entrada = falta == orc.Total && orc.Pagamento.Contains("50%");
        TxtRecebido.Text = Dinheiro.Campo(entrada ? Math.Round(falta / 2, 2, MidpointRounding.AwayFromZero) : falta);
        Focar(TxtRecebido);
    }

    private void SalvarPagamento()
    {
        decimal falta = Falta(orc);
        if (!Dinheiro.Ler(TxtRecebido.Text, out decimal valor) || valor <= 0 || valor > falta)
        {
            Erro($"Escreva um valor de 0,01 até {Valor(falta)}.", TxtRecebido);
            return;
        }
        if (orc.Status != "Aprovado")   // se pagou, é porque aceitou
        {
            orc.Status = "Aprovado";
            orc.RespondidoEm = DateTime.Today;
            OrcamentoRepo.Salvar(conta, orc);
        }
        RecebimentoRepo.Inserir(conta, new Recebimento
        {
            OrcamentoId = orc.Id, Quando = DateTime.Today, Valor = valor,
            Forma = Formas.Children.OfType<RadioButton>().First(f => f.IsChecked == true).Content as string ?? "Pix"
        });
        valorRecibo = valor;
        Ir(Etapa.Pronto);
    }

    // ===================== Avisos =====================
    private void Erro(string texto, Control? campo = null)
    {
        Escrever(texto, "Erro");
        campo?.Focus();
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}