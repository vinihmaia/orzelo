using System.Net.Mail;
using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class TelaClientes : UserControl
{
    private List<Cliente> todos = new();
    private Cliente? emEdicao;   // null = cadastrando um novo

    public TelaClientes()
    {
        InitializeComponent();
        Carregar();
        LimparFormulario();
    }

    private void Carregar()
    {
        todos = ClienteRepo.Listar(Contas.IdAtual);
        Filtrar();
    }

    private void Filtrar()
    {
        var achados = Filtro.Aplicar(todos, c => c.Nome, Busca.Text);
        Lista.ItemsSource = achados;
        Contagem.Text = todos.Count == 0
            ? "Nenhum cliente ainda. Cadastre o primeiro ao lado."
            : $"Mostrando {achados.Count} de {todos.Count}";
    }

    private void Busca_TextChanged(object sender, TextChangedEventArgs e) => Filtrar();

    // Clicar numa linha abre o cadastro dela ao lado
    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Lista.SelectedItem is not Cliente c) return;
        emEdicao = c;
        TituloForm.Text = "Editar cliente";
        TxtNome.Text = c.Nome;
        TxtWhats.Text = c.WhatsApp;
        TxtEmail.Text = c.Email;
        TxtEndereco.Text = c.Endereco;
        BtnExcluir.Visibility = BtnHistorico.Visibility = Visibility.Visible;
        Mensagem.Text = "";
    }

    private void Historico_Click(object sender, RoutedEventArgs e)
    {
        if (emEdicao != null) new JanelaHistorico(emEdicao) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Novo_Click(object sender, RoutedEventArgs e)
    {
        Lista.SelectedIndex = -1;
        LimparFormulario();
        TxtNome.Focus();
    }

    private void LimparFormulario()
    {
        emEdicao = null;
        TituloForm.Text = "Novo cliente";
        TxtNome.Text = TxtWhats.Text = TxtEmail.Text = TxtEndereco.Text = Mensagem.Text = "";
        BtnExcluir.Visibility = BtnHistorico.Visibility = Visibility.Collapsed;
    }

    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        string nome = TxtNome.Text.Trim(), email = TxtEmail.Text.Trim(), whats = Formatos.Telefone(TxtWhats.Text);
        if (nome == "") { Avisar("Digite o nome do cliente.", TxtNome); return; }
        if (!Formatos.TelefoneValido(whats)) { Avisar("Digite o WhatsApp com DDD.", TxtWhats); return; }
        if (email != "" && (!MailAddress.TryCreate(email, out var m) || m.Address != email || !m.Host.Contains('.')))
        {
            Avisar("Esse e-mail não parece válido.", TxtEmail);
            return;
        }

        long id = emEdicao?.Id ?? 0;
        if (todos.Any(c => c.Id != id && c.WhatsApp == whats && c.Nome.Equals(nome, StringComparison.CurrentCultureIgnoreCase)))
        {
            Avisar("Esse cliente já está cadastrado.", TxtNome);
            return;
        }

        ClienteRepo.Salvar(Contas.IdAtual, new Cliente
        {
            Id = id, Nome = nome, WhatsApp = whats, Email = email, Endereco = TxtEndereco.Text.Trim()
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
        var resposta = MessageBox.Show($"Excluir o cliente \"{nome}\"?\n\nNão dá para desfazer.", "Orzelo",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        if (resposta != MessageBoxResult.Yes) return;

        if (!ClienteRepo.Excluir(Contas.IdAtual, emEdicao.Id))
        {
            Escrever("Esse cliente já tem orçamento e não pode ser excluído.", "Erro");
            return;
        }
        Carregar();
        LimparFormulario();
        Escrever($"{nome} foi excluído.", "Sucesso");
    }

    private void TxtWhats_LostFocus(object sender, RoutedEventArgs e) => TxtWhats.Text = Formatos.Telefone(TxtWhats.Text);

    private void Avisar(string texto, Control campo)
    {
        Escrever(texto, "Erro");
        campo.Focus();
    }

    // cor = nome de uma cor do tema ("Erro" ou "Sucesso")
    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}