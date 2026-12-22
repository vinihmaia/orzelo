using System.IO;
using System.Windows;
using Orzelo.Data;

namespace Orzelo;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Erros inesperados mostram um aviso em vez de fechar o programa
        DispatcherUnhandledException += (s, erro) =>
        {
            MostrarErro(erro.Exception);
            erro.Handled = true;
        };
        base.OnStartup(e);
    }

    public static void MostrarErro(Exception ex)
    {
        string arquivo = Path.Combine(Banco.Pasta, "erros.log");
        try
        {
            Directory.CreateDirectory(Banco.Pasta);
            File.AppendAllText(arquivo, $"[{DateTime.Now:dd/MM/yyyy HH:mm:ss}] {ex}\n\n");
        }
        catch { /* falhar ao gravar o log não pode gerar outro erro */ }

        MessageBox.Show($"Algo deu errado:\n{ex.Message}\n\nDetalhes em:\n{arquivo}",
            "Orzelo", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}