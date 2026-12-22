using System.Windows;
using System.Windows.Controls;

namespace Orzelo.Telas;

public partial class CampoSenha : UserControl
{
    private bool mostrando;

    public CampoSenha() => InitializeComponent();

    public string Senha => mostrando ? Visivel.Text : Escondida.Password;

    public void Limpar()
    {
        Escondida.Clear();
        Visivel.Clear();
    }

    public void Focar()
    {
        if (mostrando) Visivel.Focus();
        else Escondida.Focus();
    }

    // O campo de senha do WPF não sabe mostrar o texto, então trocamos por um campo comum
    private void Olho_Click(object sender, RoutedEventArgs e)
    {
        if (mostrando)
        {
            Escondida.Password = Visivel.Text;
            Visivel.Clear();
        }
        else Visivel.Text = Escondida.Password;

        mostrando = !mostrando;
        Visivel.Visibility = mostrando ? Visibility.Visible : Visibility.Collapsed;
        Escondida.Visibility = mostrando ? Visibility.Collapsed : Visibility.Visible;
        Olho.Content = mostrando ? "\uED1A" : "\uE890";
        Focar();
    }
}