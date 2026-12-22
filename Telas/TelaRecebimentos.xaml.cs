using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Um orçamento aprovado e o que já foi pago dele
public record ContaReceber(Orcamento Orcamento, string Moeda, List<Recebimento> Pagamentos)
{
    public decimal Recebido => Pagamentos.Sum(p => p.Valor);
    public decimal Falta => Math.Max(0, Orcamento.Total - Recebido);
    public double Porcento => Orcamento.Total == 0 ? 100 : (double)Math.Min(100, Recebido / Orcamento.Total * 100);
    public string ClienteNome => Orcamento.ClienteNome;
    public string FaltaTexto => Falta == 0 ? "Pago" : $"falta {Moedas.Texto(Falta, Moeda)}";
    public string Resumo => $"{Orcamento.NumeroTexto} · recebido {Moedas.Texto(Recebido, Moeda)} de {Moedas.Texto(Orcamento.Total, Moeda)}";
}

public record PagamentoVista(Recebimento Recebimento, string Detalhe, string ValorTexto);

public partial class TelaRecebimentos : UserControl
{
    private List<ContaReceber> todos = new();
    private ContaReceber? atual;

    public TelaRecebimentos()
    {
        InitializeComponent();
        Carregar();
    }

    private void Carregar()
    {
        var moedas = MoedaRepo.Ler(Contas.IdAtual, Ajustes.Moeda);
        var pagamentos = RecebimentoRepo.Listar(Contas.IdAtual);
        todos = OrcamentoRepo.Listar(Contas.IdAtual).Where(o => o.Status == "Aprovado")
            .Select(o => new ContaReceber(o, moedas.GetValueOrDefault(o.Id, "BRL"), pagamentos.Where(p => p.OrcamentoId == o.Id).ToList()))
            .ToList();

        // Os totais somam só reais: não dá para somar moedas diferentes
        var emReais = todos.Where(c => c.Moeda == "BRL").ToList();
        var hoje = DateTime.Today;
        TotalFalta.Text = Dinheiro.Texto(emReais.Sum(c => c.Falta));
        TotalMes.Text = Dinheiro.Texto(emReais.SelectMany(c => c.Pagamentos)
            .Where(p => p.Quando.Year == hoje.Year && p.Quando.Month == hoje.Month).Sum(p => p.Valor));
        Filtrar();
    }

    private void Filtro_Click(object sender, RoutedEventArgs e) => Filtrar();

    private void Filtrar()
    {
        var lista = SoFalta.IsChecked == true ? todos.Where(c => c.Falta > 0).ToList() : todos;
        Lista.ItemsSource = lista;
        Vazio.Text = lista.Count > 0 ? "" : todos.Count == 0
            ? "Quando um orçamento for aprovado, ele aparece aqui."
            : "Tudo recebido. Parabéns!";
        Vazio.Visibility = lista.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Lista.SelectedItem is ContaReceber c) Mostrar(c);
    }

    private void Mostrar(ContaReceber c)
    {
        atual = c;
        Dica.Visibility = Visibility.Collapsed;
        Detalhe.Visibility = Visibility.Visible;
        Nome.Text = $"{c.Orcamento.NumeroTexto} · {c.ClienteNome}";
        Situacao.Text = c.Falta == 0 ? $"Pago: {Moedas.Texto(c.Recebido, c.Moeda)}" : $"Falta {Moedas.Texto(c.Falta, c.Moeda)}";
        Pagamentos.ItemsSource = c.Pagamentos.Select(p => new PagamentoVista(p, p.Detalhe, Moedas.Texto(p.Valor, c.Moeda))).ToList();
        Formulario.Visibility = c.Falta > 0 ? Visibility.Visible : Visibility.Collapsed;
        BtnRecibo.Visibility = c.Pagamentos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Sugere a entrada quando o combinado foi 50%; senão, o que falta
        bool entrada = c.Recebido == 0 && c.Orcamento.Pagamento.Contains("50%");
        TxtValor.Text = Dinheiro.Campo(entrada ? Math.Round(c.Orcamento.Total / 2, 2, MidpointRounding.AwayFromZero) : c.Falta);
        Quando.SelectedDate = DateTime.Today;
        Mensagem.Text = "";
    }

    private void Recebi_Click(object sender, RoutedEventArgs e)
    {
        if (atual is null) return;
        if (!Dinheiro.Ler(TxtValor.Text, out decimal valor) || valor <= 0 || valor > atual.Falta)
        {
            Escrever($"Digite um valor de 0,01 até {Moedas.Texto(atual.Falta, atual.Moeda)}.", "Erro");
            TxtValor.Focus();
            return;
        }
        if (Quando.SelectedDate is not { } data || data > DateTime.Today)
        {
            Escrever("Escolha a data em que o dinheiro entrou, até hoje.", "Erro");
            return;
        }

        RecebimentoRepo.Inserir(Contas.IdAtual, new Recebimento
        {
            OrcamentoId = atual.Orcamento.Id, Quando = data, Valor = valor,
            Forma = Formas.Children.OfType<RadioButton>().First(f => f.IsChecked == true).Content as string ?? "Pix"
        });
        Recarregar($"{Moedas.Texto(valor, atual.Moeda)} registrado.");
    }

    private void Remover_Click(object sender, RoutedEventArgs e)
    {
        if (atual is null || sender is not Button { Tag: Recebimento r }) return;
        var resposta = MessageBox.Show($"Apagar o pagamento de {Moedas.Texto(r.Valor, atual.Moeda)} do dia {r.Quando:dd/MM/yyyy}?",
            "Orzelo", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (resposta != MessageBoxResult.Yes) return;
        RecebimentoRepo.Excluir(Contas.IdAtual, r.Id);
        Recarregar("Pagamento apagado.");
    }

    // Atualiza tudo e continua mostrando o mesmo orçamento, mesmo que ele tenha saído do filtro
    private void Recarregar(string mensagem)
    {
        long id = atual!.Orcamento.Id;
        Carregar();
        if (todos.FirstOrDefault(c => c.Orcamento.Id == id) is { } mesmo) Mostrar(mesmo);
        Escrever(mensagem, "Sucesso");
    }

    private void Recibo_Click(object sender, RoutedEventArgs e)
    {
        if (atual is null || atual.Pagamentos.Count == 0) return;
        var janela = new JanelaPdf(atual.Orcamento, atual.Moeda) { Owner = Window.GetWindow(this) };
        janela.TipoRecibo.IsChecked = true;
        janela.TxtRecebido.Text = Dinheiro.Campo(atual.Pagamentos[0].Valor);   // o primeiro da lista é o mais novo
        janela.ShowDialog();
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}