using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class PainelBackup : UserControl
{
    private readonly Action sair;   // volta para o login

    public PainelBackup(Action sair)
    {
        InitializeComponent();
        this.sair = sair;
    }

    private async void Fazer_Click(object sender, RoutedEventArgs e)
    {
        string senha = SenhaBackup.Senha;
        if (Contas.ProblemaSenha(Contas.UsuarioAtual, senha) is { } problema) { Escrever(problema, "Erro"); SenhaBackup.Focar(); return; }
        if (senha != SenhaBackup2.Senha) { Escrever("As duas senhas do backup estão diferentes.", "Erro"); SenhaBackup2.Focar(); return; }
        if (!await SenhaCerta()) return;

        var dialogo = new SaveFileDialog
        {
            Title = "Salvar backup", Filter = "Backup do Orzelo (*.orzelo)|*.orzelo",
            FileName = $"backup-orzelo-{DateTime.Today:yyyy-MM-dd}.orzelo"
        };
        if (dialogo.ShowDialog() != true) return;
        if (!await Trabalhar(() => Backup.Salvar(dialogo.FileName, senha))) return;

        foreach (var campo in new[] { SenhaConta, SenhaBackup, SenhaBackup2 }) campo.Limpar();
        Escrever("Backup salvo! Guarde uma cópia fora deste computador.", "Sucesso");
    }

    private async void Restaurar_Click(object sender, RoutedEventArgs e)
    {
        string senha = SenhaRestaurar.Senha;
        if (senha == "") { Escrever("Digite a senha do backup.", "Erro"); SenhaRestaurar.Focar(); return; }
        if (!await SenhaCerta()) return;

        var dialogo = new OpenFileDialog { Title = "Escolher backup", Filter = "Backup do Orzelo (*.orzelo)|*.orzelo" };
        if (dialogo.ShowDialog() != true || !Confirmar()) return;
        if (await Trabalhar(() => Backup.Restaurar(dialogo.FileName, senha))) Terminar();
    }

    private async void Copia_Click(object sender, RoutedEventArgs e)
    {
        if (!await SenhaCerta()) return;
        var dialogo = new OpenFileDialog
        {
            Title = "Abra a pasta do dia e escolha o orzelo.db", Filter = "Cópia do Orzelo (orzelo.db)|orzelo.db",
            InitialDirectory = Backup.PastaCopias
        };
        if (dialogo.ShowDialog() != true || !Confirmar()) return;
        if (await Trabalhar(() => Backup.RestaurarCopia(dialogo.FileName))) Terminar();
    }

    private void Pasta_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(Backup.PastaCopias);
        Process.Start(new ProcessStartInfo { FileName = Backup.PastaCopias, UseShellExecute = true });
    }

    private static bool Confirmar() => MessageBox.Show(
        "Isso troca os dados de TODAS as contas deste computador.\n\n" +
        "Os dados atuais serão guardados antes, e o Orzelo vai voltar para o login.\n\nContinuar?",
        "Restaurar", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Terminar()
    {
        MessageBox.Show("Dados restaurados! Entre com o usuário e a senha que você usava quando a cópia foi feita.",
            "Orzelo", MessageBoxButton.OK, MessageBoxImage.Information);
        sair();
    }

    // Faz o trabalho pesado fora da tela. Devolve false e mostra o motivo se falhar.
    private async Task<bool> Trabalhar(Action tarefa)
    {
        Escrever("Trabalhando...", "TextoSuave");
        IsEnabled = false;
        try
        {
            await Task.Run(tarefa);
            return true;
        }
        catch (FormatException ex) { Escrever(ex.Message, "Erro"); }
        catch (Exception ex)
        {
            Escrever("Não deu certo. Veja o aviso.", "Erro");
            App.MostrarErro(ex);
        }
        finally { IsEnabled = true; }
        return false;
    }

    private async Task<bool> SenhaCerta()
    {
        string senha = SenhaConta.Senha;
        if (senha == "") { Escrever("Digite sua senha de entrada, no topo desta tela.", "Erro"); SenhaConta.Focar(); return false; }

        Resultado resultado;
        IsEnabled = false;
        try { resultado = await Task.Run(() => Contas.Confirmar(senha)); }
        finally { IsEnabled = true; }
        if (resultado.Ok) return true;

        Escrever(resultado.Espera > TimeSpan.Zero ? Contas.TextoEspera(resultado.Espera) : "Sua senha de entrada está incorreta.", "Erro");
        SenhaConta.Limpar();
        SenhaConta.Focar();
        return false;
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
        Mensagem.BringIntoView();
    }
}