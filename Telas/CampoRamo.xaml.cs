using System.Windows.Controls;
using System.Windows.Input;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Campo que filtra os ramos enquanto a pessoa digita
public partial class CampoRamo : UserControl
{
    private bool escolhendo;   // evita que a lista abra quando o texto muda pelo código

    public CampoRamo() => InitializeComponent();

    public event EventHandler? Mudou;

    public string Escolhido => Texto.Text.Trim();

    // Preenche o campo com um valor já salvo, sem abrir a lista
    public void Definir(string ramo)
    {
        escolhendo = true;
        Texto.Text = ramo;
        escolhendo = false;
    }

    private void Texto_TextChanged(object sender, TextChangedEventArgs e)
    {
        Mudou?.Invoke(this, EventArgs.Empty);
        if (escolhendo) return;

        var achados = Filtro.Aplicar(Ramos.Todos, r => r, Texto.Text);
        if (achados.Count == 0) achados.Add(Ramos.Outro);
        Lista.ItemsSource = achados;
        Janelinha.IsOpen = Texto.Text.Trim() != "";
    }

    private void Escolher(string ramo)
    {
        Definir(ramo);
        Texto.CaretIndex = ramo.Length;
        Janelinha.IsOpen = false;
        Texto.Focus();
    }

    // Enter escolhe o primeiro; seta para baixo entra na lista; Esc fecha
    private void Texto_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Janelinha.IsOpen) return;
        if (e.Key == Key.Enter && Lista.Items.Count > 0)
        {
            Escolher((string)Lista.Items[0]!);
            e.Handled = true;
        }
        else if (e.Key == Key.Down)
        {
            Lista.SelectedIndex = 0;
            (Lista.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Janelinha.IsOpen = false;
            e.Handled = true;
        }
    }

    private void Lista_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Lista.SelectedItem is not string ramo) return;
        Escolher(ramo);
        e.Handled = true;
    }

    private void Lista_Clique(object sender, MouseButtonEventArgs e)
    {
        if (Lista.SelectedItem is string ramo) Escolher(ramo);
    }

    // Ao sair do campo, fecha a lista (a não ser que a pessoa tenha ido para ela)
    private void Texto_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is not (ListBoxItem or ListBox or ScrollViewer)) Janelinha.IsOpen = false;
    }
}