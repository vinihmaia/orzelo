using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class TelaServicos : UserControl
{
    private readonly string ramo;
    private List<Servico> todos = new();
    private Servico? emEdicao;   // null = cadastrando um novo

    public TelaServicos()
    {
        InitializeComponent();
        ramo = EmpresaRepo.Ler(Contas.IdAtual).Ramo;
        Carregar();
        LimparFormulario();
    }

    private void Carregar()
    {
        todos = ServicoRepo.Listar(Contas.IdAtual);
        Filtrar();

        // Sugestões do ramo que ainda não foram cadastradas
        var faltam = ServicosProntos.Para(ramo).Where(nome => !JaExiste(nome, 0)).ToList();
        Prontos.ItemsSource = faltam;
        TituloProntos.Text = $"Serviços prontos do seu ramo: {ramo}";
        FaixaProntos.Visibility = faltam.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool JaExiste(string nome, long menosEste) =>
        todos.Any(s => s.Id != menosEste && s.Nome.Equals(nome, StringComparison.CurrentCultureIgnoreCase));

    private void Filtrar()
    {
        var achados = Filtro.Aplicar(todos, s => s.Nome, Busca.Text);
        Lista.ItemsSource = achados;
        Contagem.Text = todos.Count == 0
            ? "Nenhum serviço ainda. Cadastre o primeiro ao lado."
            : $"Mostrando {achados.Count} de {todos.Count}";
    }

    private void Busca_TextChanged(object sender, TextChangedEventArgs e) => Filtrar();

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Lista.SelectedItem is not Servico s) return;
        emEdicao = s;
        TituloForm.Text = "Editar serviço";
        TxtNome.Text = s.Nome;
        TxtPreco.Text = Dinheiro.Campo(s.Preco);
        TxtCusto.Text = Dinheiro.Campo(s.Custo);
        MarcarUnidade(s.Unidade);
        BtnExcluir.Visibility = Visibility.Visible;
        Mensagem.Text = "";
    }

    private void Novo_Click(object sender, RoutedEventArgs e)
    {
        Lista.SelectedIndex = -1;
        LimparFormulario();
        TxtNome.Focus();
    }

    // Serviço pronto: já vem com o nome, falta só o preço
    private void Pronto_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Content: string nome }) return;
        Lista.SelectedIndex = -1;
        LimparFormulario();
        TxtNome.Text = nome;
        TxtPreco.Focus();
    }

    private void LimparFormulario()
    {
        emEdicao = null;
        TituloForm.Text = "Novo serviço";
        TxtNome.Text = TxtPreco.Text = TxtCusto.Text = Mensagem.Text = "";
        MarcarUnidade("serviço");
        MostrarLucro();
        BtnExcluir.Visibility = Visibility.Collapsed;
    }

    private void MarcarUnidade(string unidade)
    {
        foreach (var opcao in Unidades.Children.OfType<RadioButton>())
            opcao.IsChecked = (string)opcao.Content == unidade;
    }

    private string UnidadeMarcada() =>
        Unidades.Children.OfType<RadioButton>().FirstOrDefault(o => o.IsChecked == true)?.Content as string ?? "serviço";

    private void Valor_TextChanged(object sender, TextChangedEventArgs e) => MostrarLucro();

    private void MostrarLucro()
    {
        if (!Dinheiro.Ler(TxtPreco.Text, out decimal preco) || !Dinheiro.Ler(TxtCusto.Text, out decimal custo) || preco <= 0)
        {
            Lucro.Text = "Preencha o custo para ver o lucro. Só você vê.";
            Lucro.SetResourceReference(TextBlock.ForegroundProperty, "TextoSuave");
            return;
        }
        decimal lucro = preco - custo;
        Lucro.Text = lucro < 0
            ? $"Prejuízo de {Dinheiro.Texto(-lucro)}: o custo está maior que o preço."
            : $"Lucro: {Dinheiro.Texto(lucro)} ({lucro / preco:P0}). Só você vê.";
        Lucro.SetResourceReference(TextBlock.ForegroundProperty, lucro < 0 ? "Erro" : "Sucesso");
    }

    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        string nome = TxtNome.Text.Trim();
        long id = emEdicao?.Id ?? 0;
        decimal custo = 0;
        if (nome == "") { Avisar("Digite o nome do serviço.", TxtNome); return; }
        if (JaExiste(nome, id)) { Avisar("Você já tem um serviço com esse nome.", TxtNome); return; }
        if (!Dinheiro.Ler(TxtPreco.Text, out decimal preco) || preco <= 0) { Avisar("Digite o preço. Exemplo: 45,00", TxtPreco); return; }
        if (TxtCusto.Text.Trim() != "" && !Dinheiro.Ler(TxtCusto.Text, out custo)) { Avisar("Confira o custo. Exemplo: 17,50", TxtCusto); return; }

        ServicoRepo.Salvar(Contas.IdAtual, new Servico
        {
            Id = id, Nome = nome, Unidade = UnidadeMarcada(), Preco = preco, Custo = custo
        });
        Busca.Text = "";
        Carregar();
        LimparFormulario();
        Escrever($"{nome} foi salvo.", "Sucesso");
    }

    private void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (emEdicao is null) return;
        string nome = emEdicao.Nome;
        var resposta = MessageBox.Show($"Excluir o serviço \"{nome}\"?\n\nNão dá para desfazer.", "Orzelo",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (resposta != MessageBoxResult.Yes) return;

        ServicoRepo.Excluir(Contas.IdAtual, emEdicao.Id);
        Carregar();
        LimparFormulario();
        Escrever($"{nome} foi excluído.", "Sucesso");
    }

    private void Avisar(string texto, Control campo)
    {
        Escrever(texto, "Erro");
        campo.Focus();
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}