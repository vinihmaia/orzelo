using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Uma linha da lista: o orçamento e os textos já prontos na moeda certa
public record LinhaOrcamento(Orcamento Orcamento, string Moeda)
{
    public string ClienteNome => Orcamento.ClienteNome;
    public string Detalhe => Orcamento.Detalhe;
    public string Situacao => Orcamento.Situacao;
    public string TotalTexto => Moedas.Texto(Orcamento.Total, Moeda);
}

public partial class TelaOrcamentos : UserControl
{
    private readonly Action<UIElement> mostrar;   // função da janela principal que troca de tela
    private List<LinhaOrcamento> todos = new();

    public TelaOrcamentos(Action<UIElement> mostrar, string mensagem = "")
    {
        InitializeComponent();
        this.mostrar = mostrar;
        Mensagem.Text = mensagem;
        Carregar();
    }

    private void Carregar()
    {
        var orcamentos = OrcamentoRepo.Listar(Contas.IdAtual);
        var moedas = MoedaRepo.Ler(Contas.IdAtual, Ajustes.Moeda);
        todos = orcamentos.Select(o => new LinhaOrcamento(o, moedas.GetValueOrDefault(o.Id, "BRL"))).ToList();
        Filtrar();
    }

    private void Filtrar()
    {
        var achados = Filtro.Aplicar(todos, l => l.ClienteNome, Busca.Text);
        Lista.ItemsSource = achados;
        Contagem.Text = todos.Count == 0
            ? "Nenhum orçamento ainda. Que tal fazer o primeiro?"
            : $"Mostrando {achados.Count} de {todos.Count}";
    }

    private void Busca_TextChanged(object sender, TextChangedEventArgs e) => Filtrar();
    private void Novo_Click(object sender, RoutedEventArgs e) => mostrar(TelaEditor.Novo(mostrar));

    private void Abrir_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LinhaOrcamento l }) mostrar(new TelaEditor(mostrar, l.Orcamento));
    }

    private void Duplicar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LinhaOrcamento l }) mostrar(TelaEditor.Copia(mostrar, l.Orcamento));
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: LinhaOrcamento l }) return;
        if (EmpresaRepo.Ler(Contas.IdAtual).Nome == "")
        {
            MessageBox.Show("Antes do primeiro PDF, preencha o nome do seu comércio em \"Minha empresa\".",
                "Orzelo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var janela = new JanelaPdf(l.Orcamento, l.Moeda) { Owner = Window.GetWindow(this) };
        janela.ShowDialog();
        if (!janela.Alterou) return;
        Mensagem.Text = $"Orçamento {l.Orcamento.NumeroTexto} marcado como enviado.";
        Carregar();
    }

    private void Renovar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: LinhaOrcamento l }) return;
        var o = l.Orcamento;
        var resposta = MessageBox.Show(
            $"Renovar o orçamento {o.NumeroTexto} por mais {o.ValidadeDias} dias?\n\n" +
            "Sim = manter os preços antigos\nNão = usar os preços atuais dos seus serviços",
            "Orzelo", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (resposta == MessageBoxResult.Cancel) return;

        if (resposta == MessageBoxResult.No)
        {
            var servicos = ServicoRepo.Listar(Contas.IdAtual);
            foreach (var item in o.Itens)
            {
                var atual = servicos.FirstOrDefault(s => s.Nome.Equals(item.Nome, StringComparison.CurrentCultureIgnoreCase));
                if (atual is null) continue;   // saiu do cadastro: mantém o preço antigo
                item.Preco = atual.Preco;
                item.Custo = atual.Custo;
            }
        }

        o.ValidoAte = DateTime.Today.AddDays(o.ValidadeDias);
        o.EnviadoEm = DateTime.Today;
        OrcamentoRepo.Salvar(Contas.IdAtual, o);
        Mensagem.Text = $"Orçamento {o.NumeroTexto} renovado até {o.ValidoAte:dd/MM/yyyy}. Total: {l.TotalTexto}.";
        Carregar();
    }
}