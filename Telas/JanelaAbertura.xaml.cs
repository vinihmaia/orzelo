using System.Windows;
using System.Windows.Media.Animation;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class JanelaAbertura : Window
{
    private bool fechada;

    public JanelaAbertura()
    {
        InitializeComponent();
        Loaded += (s, e) => Logo.Abrir(Continuar);
        Closed += (s, e) => fechada = true;
    }

    // Chamado quando o logo termina de se desenhar
    private async void Continuar()
    {
        try
        {
            var aparecer = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350));
            Nome.BeginAnimation(OpacityProperty, aparecer);
            Frase.BeginAnimation(OpacityProperty, aparecer);
            Logo.Girar();

            var tempoMinimo = Task.Delay(1200);   // para dar tempo de ler o nome
            bool pronto = await PrepararBanco();
            await tempoMinimo;

            if (fechada) return;                    // a pessoa fechou durante a abertura
            if (pronto) new JanelaLogin().Show();   // abre a próxima janela antes de fechar esta
        }
        catch (Exception ex) { App.MostrarErro(ex); }
        Close();
    }

    private async Task<bool> PrepararBanco()
    {
        try { await Task.Run(Banco.Preparar); }
        catch (BancoTrancado ex)
        {
            var resposta = MessageBox.Show(this,
                $"{ex.Message}\n\nPosso guardar esse banco de lado, sem apagar, e abrir o Orzelo vazio. " +
                "Depois você restaura um backup em Configurações.\n\nContinuar?",
                "Orzelo", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (resposta != MessageBoxResult.Yes) return false;
            await Task.Run(() =>
            {
                Banco.GuardarTrancado();
                Banco.Preparar();
            });
        }

        // Se só a cópia do dia falhar, avisa, mas deixa o programa abrir
        try { await Task.Run(Backup.CopiaDoDia); }
        catch (Exception ex) { App.MostrarErro(ex); }
        return true;
    }
}