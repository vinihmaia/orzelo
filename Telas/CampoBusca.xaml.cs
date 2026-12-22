using System.Windows.Controls;
using System.Windows.Input;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Uma linha da lista: o que aparece e o que está por trás (um cliente, um serviço...)
public record Opcao(string Nome, string Detalhe, object Valor);

// Campo que filtra pela primeira letra. Serve para clientes e para serviços.
public partial class CampoBusca : UserControl
{
    private bool escolhendo;   // evita que a lista abra quando o texto muda pelo código

    public CampoBusca() => InitializeComponent();

    public List<Opcao> Opcoes { get; set; } = new();
    public Func<string, Opcao>? SeNaoAchar { get; set; }   // opção extra quando nada combina
    public event Action<Opcao>? Escolheu;
    public event Action? Digitou;

    public void Definir(string texto)
    {
        escolhendo = true;
        Texto.Text = texto;
        Texto.CaretIndex = texto.Length;
        escolhendo = false;
    }

    public void Focar() => Texto.Focus();

    private void Texto_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (escolhendo) return;
        Digitou?.Invoke();

        string busca = Texto.Text.Trim();
        var achados = Filtro.Aplicar(Opcoes, o => o.Nome, busca);
        if (achados.Count == 0 && busca != "" && SeNaoAchar != null) achados.Add(SeNaoAchar(busca));
        Lista.ItemsSource = achados;
        Janelinha.IsOpen = busca != "" && achados.Count > 0;
    }

    private void Escolher(Opcao opcao)
    {
        Janelinha.IsOpen = false;
        Definir(opcao.Nome);
        Texto.Focus();
        Escolheu?.Invoke(opcao);
    }

    // Enter escolhe o primeiro; seta para baixo entra na lista; Esc fecha
    private void Texto_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Janelinha.IsOpen) return;
        if (e.Key == Key.Enter && Lista.Items.Count > 0) Escolher((Opcao)Lista.Items[0]!);
        else if (e.Key == Key.Down)
        {
            Lista.SelectedIndex = 0;
            (Lista.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
        }
        else if (e.Key == Key.Escape) Janelinha.IsOpen = false;
        else return;
        e.Handled = true;
    }

    private void Lista_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Lista.SelectedItem is not Opcao opcao) return;
        Escolher(opcao);
        e.Handled = true;
    }

    private void Lista_Clique(object sender, MouseButtonEventArgs e)
    {
        if (Lista.SelectedItem is Opcao opcao) Escolher(opcao);
    }

    private void Texto_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is not (ListBoxItem or ListBox or ScrollViewer)) Janelinha.IsOpen = false;
    }
}