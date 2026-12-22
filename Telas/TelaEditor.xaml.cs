using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Uma linha da tabela de itens. Avisa a tela sempre que a pessoa muda quantidade ou preço.
public class LinhaItem : INotifyPropertyChanged
{
    private static readonly CultureInfo BR = new("pt-BR");
    private string qtd = "1", preco = "";

    public string Nome { get; init; } = "";
    public string Unidade { get; init; } = "serviço";
    public decimal Custo { get; init; }
    public string PorUnidade => $"por {Unidade}";

    public string QtdTexto { get => qtd; set { qtd = value; Avisar(); } }
    public string PrecoTexto { get => preco; set { preco = value; Avisar(); } }

    public bool Valida => Dinheiro.Ler(qtd, out decimal q) && q > 0 && Dinheiro.Ler(preco, out _);
    public string TotalTexto => Dinheiro.Texto(ParaItem().Total);

    public ItemOrcamento ParaItem() => new()
    {
        Nome = Nome, Unidade = Unidade, Custo = Custo,
        Quantidade = Dinheiro.Ler(qtd, out decimal q) ? q : 0,
        Preco = Dinheiro.Ler(preco, out decimal p) ? p : 0
    };

    public static LinhaItem De(ItemOrcamento i) => new()
    {
        Nome = i.Nome, Unidade = i.Unidade, Custo = i.Custo,
        QtdTexto = i.Quantidade.ToString("0.##", BR), PrecoTexto = i.Preco.ToString("N2", BR)
    };

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Mudou;

    private void Avisar()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalTexto)));
        Mudou?.Invoke();
    }
}

public record FotoVista(BitmapSource Imagem, string Caminho);

public partial class TelaEditor : UserControl
{
    private readonly Action<UIElement> mostrar;
    private readonly Orcamento original;
    private readonly ObservableCollection<LinhaItem> linhas = new();   // a tabela acompanha esta lista sozinha
    private readonly List<string> fotos;
    private long clienteId;
    private bool carregando = true, alterado;

    // ===================== Formas de abrir =====================
    public static TelaEditor Novo(Action<UIElement> mostrar)
    {
        int dias = Condicoes.Validade(Contas.IdAtual);
        return new TelaEditor(mostrar, new Orcamento
        {
            ValidadeDias = dias, ValidoAte = DateTime.Today.AddDays(dias), Pagamento = Condicoes.Pagamento(Contas.IdAtual)
        });
    }

    // Copia itens, condições e fotos. O cliente fica em branco de propósito.
    public static TelaEditor Copia(Action<UIElement> mostrar, Orcamento o)
    {
        var tela = new TelaEditor(mostrar, new Orcamento
        {
            ValidadeDias = o.ValidadeDias, ValidoAte = DateTime.Today.AddDays(o.ValidadeDias),
            DescontoTipo = o.DescontoTipo, Desconto = o.Desconto, Pagamento = o.Pagamento, Itens = o.Itens
        }, FotosOrcamento.Listar(o.Id));
        tela.Escrever($"Cópia do orçamento {o.NumeroTexto}. Escolha o cliente e salve.", "Sucesso");
        return tela;
    }

    public TelaEditor(Action<UIElement> mostrar, Orcamento orcamento, List<string>? fotosDaCopia = null)
    {
        InitializeComponent();
        this.mostrar = mostrar;
        original = orcamento;
        fotos = fotosDaCopia ?? (orcamento.Id == 0 ? new List<string>() : FotosOrcamento.Listar(orcamento.Id));

        Titulo.Text = orcamento.Id == 0 ? "Novo orçamento" : $"Orçamento {orcamento.NumeroTexto}";
        Situacao.Text = orcamento.Situacao;

        // Cliente
        clienteId = orcamento.ClienteId;
        BuscaCliente.Opcoes = ClienteRepo.Listar(Contas.IdAtual).Select(c => new Opcao(c.Nome, c.WhatsApp, c)).ToList();
        BuscaCliente.Definir(orcamento.ClienteNome);
        BuscaCliente.Escolheu += opcao => { clienteId = ((Cliente)opcao.Valor).Id; Mudou(); };
        BuscaCliente.Digitou += () => { clienteId = 0; Mudou(); };   // mexeu no nome: precisa escolher de novo

        // Serviços
        BuscaServico.Opcoes = ServicoRepo.Listar(Contas.IdAtual)
            .Select(s => new Opcao(s.Nome, $"{s.PrecoTexto} por {s.Unidade}", s)).ToList();
        BuscaServico.SeNaoAchar = texto => new Opcao($"Adicionar \"{texto}\"", "só neste orçamento", new Servico { Nome = texto });
        BuscaServico.Escolheu += opcao => AdicionarServico((Servico)opcao.Valor);
        foreach (var item in orcamento.Itens) AdicionarLinha(LinhaItem.De(item));
        Itens.ItemsSource = linhas;

        // Condições e desconto
        TxtValidade.Text = orcamento.ValidadeDias.ToString();
        TxtPagamento.Text = orcamento.Pagamento;
        TxtDesconto.Text = Dinheiro.Campo(orcamento.Desconto);
        TipoReais.IsChecked = orcamento.DescontoTipo == "R$";
        TipoPorcento.IsChecked = orcamento.DescontoTipo != "R$";

        MostrarFotos();
        ArrumarBotoes();
        carregando = false;
        Recalcular();
    }

    // Cada situação tem os próprios botões
    private void ArrumarBotoes()
    {
        string s = original.Status;
        bool aprovado = s == "Aprovado";
        Editavel.IsEnabled = !aprovado;
        AvisoAprovado.Visibility = Ver(aprovado);
        BtnSalvar.Content = s == "Rascunho" ? "Salvar rascunho" : "Salvar";
        BtnSalvar.Visibility = Ver(!aprovado);
        BtnEnviado.Visibility = Ver(s == "Rascunho");
        BtnAprovado.Visibility = Ver(s is "Enviado" or "Recusado");
        BtnRecusado.Visibility = Ver(s == "Enviado");
        BtnDesfazer.Visibility = Ver(aprovado);
        BtnDuplicar.Visibility = Ver(original.Id != 0);
        BtnExcluir.Visibility = Ver(original.Id != 0 && !aprovado);
    }

    private static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

    // ===================== Itens =====================
    private void AdicionarServico(Servico s)
    {
        BuscaServico.Definir("");
        var igual = linhas.FirstOrDefault(l => l.Nome.Equals(s.Nome, StringComparison.CurrentCultureIgnoreCase));
        if (igual != null && Dinheiro.Ler(igual.QtdTexto, out decimal q)) igual.QtdTexto = (q + 1).ToString("0.##", new CultureInfo("pt-BR"));
        else AdicionarLinha(new LinhaItem { Nome = s.Nome, Unidade = s.Unidade, Custo = s.Custo, PrecoTexto = Dinheiro.Campo(s.Preco) });

        Itens.Items.Refresh();   // atualiza a quantidade na tela
        Mudou();
    }

    private void AdicionarLinha(LinhaItem linha)
    {
        linha.Mudou += Mudou;
        linhas.Add(linha);
    }

    private void RemoverItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: LinhaItem linha }) return;
        linhas.Remove(linha);
        Mudou();
    }

    // ===================== Contas na tela =====================
    private void Campo_TextChanged(object sender, TextChangedEventArgs e) => Mudou();
    private void Tipo_Click(object sender, RoutedEventArgs e) => Mudou();

    private void Mudou()
    {
        if (carregando) return;
        alterado = true;
        Mensagem.Text = "";
        Recalcular();
    }

    // Junta o que está na tela em um orçamento, para usar as mesmas contas do banco
    private Orcamento DaTela() => new()
    {
        DescontoTipo = TipoReais.IsChecked == true ? "R$" : "%",
        Desconto = Dinheiro.Ler(TxtDesconto.Text, out decimal d) ? d : 0,
        Itens = linhas.Select(l => l.ParaItem()).ToList()
    };

    private void Recalcular()
    {
        var o = DaTela();
        ValorSubtotal.Text = Dinheiro.Texto(o.Subtotal);
        ValorDesconto.Text = o.ValorDesconto > 0 ? $"Desconto de {Dinheiro.Texto(o.ValorDesconto)}" : "";
        ValorTotal.Text = Dinheiro.Texto(o.Total);

        string porcento = o.Total > 0 ? $" ({o.Lucro / o.Total:P0})" : "";
        ValorLucro.Text = $"Seu lucro: {Dinheiro.Texto(o.Lucro)}{porcento}. Não aparece no PDF.";
        ValorLucro.SetResourceReference(TextBlock.ForegroundProperty, o.Lucro < 0 ? "Erro" : "Sucesso");
        int semCusto = o.Itens.Count(i => i.Custo == 0);
        AvisoCusto.Text = semCusto > 0 ? $"Atenção: {semCusto} item(ns) sem custo cadastrado. O lucro real pode ser menor." : "";

        ValeAte.Text = LerDias(out int dias) ? $"Vale até {CalcularValidade(dias, original.Status):dd/MM/yyyy}" : "Digite de 1 a 365 dias";
    }

    private bool LerDias(out int dias) => int.TryParse(TxtValidade.Text.Trim(), out dias) && dias is >= 1 and <= 365;

    // Um orçamento já enviado mantém a data, a não ser que a pessoa mude os dias
    private DateTime CalcularValidade(int dias, string novoStatus)
    {
        bool contaDeNovo = original.Id == 0 || original.Status == "Rascunho" || dias != original.ValidadeDias
                           || (novoStatus == "Enviado" && original.Status != "Enviado");
        return contaDeNovo ? DateTime.Today.AddDays(dias) : original.ValidoAte;
    }

    // ===================== Fotos =====================
    private void AdicionarFoto_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog
        {
            Title = "Escolher fotos", Multiselect = true, Filter = "Fotos (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
        };
        if (dialogo.ShowDialog() != true) return;

        var novas = dialogo.FileNames.Where(f => !fotos.Contains(f)).ToList();
        int cabem = FotosOrcamento.Maximo - fotos.Count;
        fotos.AddRange(novas.Take(cabem));
        Mudou();
        MostrarFotos();
        if (novas.Count > cabem) Escrever($"O limite é de {FotosOrcamento.Maximo} fotos. As outras ficaram de fora.", "Erro");
    }

    private void RemoverFoto_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string caminho }) return;
        fotos.Remove(caminho);
        Mudou();
        MostrarFotos();
    }

    private void MostrarFotos()
    {
        var vistas = new List<FotoVista>();
        foreach (var caminho in fotos.ToList())
        {
            try { vistas.Add(new FotoVista(FotosOrcamento.Abrir(caminho, 160), caminho)); }
            catch
            {
                fotos.Remove(caminho);
                Escrever("Uma das fotos não pôde ser aberta e ficou de fora. Use JPG ou PNG.", "Erro");
            }
        }
        Fotos.ItemsSource = vistas;
        TituloFotos.Text = $"Fotos do serviço ({fotos.Count} de {FotosOrcamento.Maximo})";
        BtnFoto.Visibility = Ver(fotos.Count < FotosOrcamento.Maximo);
    }

    // ===================== Salvar =====================
    private void Salvar_Click(object sender, RoutedEventArgs e) => Salvar(original.Status);
    private void Enviado_Click(object sender, RoutedEventArgs e) => Salvar("Enviado");
    private void Aprovado_Click(object sender, RoutedEventArgs e) => Salvar("Aprovado");
    private void Recusado_Click(object sender, RoutedEventArgs e) => Salvar("Recusado");

    private void Desfazer_Click(object sender, RoutedEventArgs e)
    {
        var resposta = MessageBox.Show("Desfazer a aprovação? O orçamento volta para \"enviado\" e pode ser editado.", "Orzelo",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (resposta == MessageBoxResult.Yes) Salvar("Enviado");
    }

    private void Salvar(string status)
    {
        if (clienteId == 0) { Escrever("Escolha o cliente na lista. Se ele for novo, cadastre antes em Clientes.", "Erro"); BuscaCliente.Focar(); return; }
        if (linhas.Count == 0) { Escrever("Adicione pelo menos um serviço.", "Erro"); BuscaServico.Focar(); return; }
        if (linhas.FirstOrDefault(l => !l.Valida) is { } ruim) { Escrever($"Confira a quantidade e o preço de \"{ruim.Nome}\".", "Erro"); return; }
        if (TxtDesconto.Text.Trim() != "" && !Dinheiro.Ler(TxtDesconto.Text, out _)) { Escrever("Confira o desconto.", "Erro"); TxtDesconto.Focus(); return; }
        if (!LerDias(out int dias)) { Escrever("A validade precisa ser de 1 a 365 dias.", "Erro"); TxtValidade.Focus(); return; }

        bool respondido = status is "Aprovado" or "Recusado";
        var o = DaTela();
        o.Id = original.Id;
        o.Numero = original.Numero;
        o.Criado = original.Criado;
        o.ClienteId = clienteId;
        o.Status = status;
        o.ValidadeDias = dias;
        o.Pagamento = TxtPagamento.Text.Trim();
        o.EnviadoEm = status == "Enviado" && original.EnviadoEm is null ? DateTime.Today : original.EnviadoEm;
        o.RespondidoEm = !respondido ? null : original.Status == status ? original.RespondidoEm : DateTime.Today;
        // Desfazer uma aprovação não estica o prazo: a data antiga continua valendo
        o.ValidoAte = original.Status is "Aprovado" or "Recusado" ? original.ValidoAte : CalcularValidade(dias, status);

        OrcamentoRepo.Salvar(Contas.IdAtual, o);

        string aviso = $"Orçamento {o.NumeroTexto} salvo como {status.ToLower()}.";
        try { FotosOrcamento.Sincronizar(o.Id, fotos); }
        catch { aviso += " Mas uma das fotos não pôde ser guardada: abra e adicione de novo."; }
        mostrar(new TelaOrcamentos(mostrar, aviso));
    }

    // ===================== Outros botões =====================
    private void Voltar_Click(object sender, RoutedEventArgs e)
    {
        if (alterado)
        {
            var resposta = MessageBox.Show("Sair sem salvar as mudanças?", "Orzelo",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (resposta != MessageBoxResult.Yes) return;
        }
        mostrar(new TelaOrcamentos(mostrar));
    }

    private void Duplicar_Click(object sender, RoutedEventArgs e) => mostrar(Copia(mostrar, original));

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        var resposta = MessageBox.Show($"Excluir o orçamento {original.NumeroTexto}?\n\nNão dá para desfazer.", "Orzelo",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (resposta != MessageBoxResult.Yes) return;
        OrcamentoRepo.Excluir(Contas.IdAtual, original.Id);
        try { FotosOrcamento.Excluir(original.Id); } catch { /* sobra de foto não atrapalha */ }
        mostrar(new TelaOrcamentos(mostrar, $"Orçamento {original.NumeroTexto} excluído."));
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}