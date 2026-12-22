using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Orzelo.Data;
using Orzelo.Servicos;
using Orzelo.Telas;

namespace Orzelo;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer relogio = new() { Interval = TimeSpan.FromSeconds(10) };
    private long ultimaAcao = Environment.TickCount64;   // não depende do relógio do Windows
    private bool menuAberto;

    // De quem é esta janela: usado para saber se a mesma pessoa voltou do bloqueio
    public long ContaId { get; } = Contas.IdAtual;

    public MainWindow()
    {
        InitializeComponent();
        Tema.Carregar();
        Tema.Aplicar(this);
        ModoFacil();

        // Qualquer uso do programa reinicia a contagem para bloquear
        PreviewMouseMove += (s, e) => MarcarUso();
        PreviewMouseDown += (s, e) => MarcarUso();
        PreviewMouseWheel += (s, e) => MarcarUso();
        PreviewKeyDown += (s, e) => MarcarUso();
        relogio.Tick += (s, e) => VerificarParado();
        relogio.Start();
        Closed += (s, e) => relogio.Stop();
    }

    // ===================== Os dois modos =====================
    private void ModoFacil()
    {
        MenuLateral.Visibility = Visibility.Collapsed;
        Mostrar(new TelaFacil(ModoCompleto, Sair));
    }

    private void ModoCompleto()
    {
        MenuLateral.Visibility = Visibility.Visible;
        IrPara("Painel");
    }

    private void ModoFacil_Click(object sender, RoutedEventArgs e) => ModoFacil();

    // ===================== Bloqueio por ficar parado =====================
    private void MarcarUso() => ultimaAcao = Environment.TickCount64;

    private void VerificarParado()
    {
        // Com uma janela aberta por cima (PDF, histórico), espera ela fechar
        if (OwnedWindows.Count > 0) { MarcarUso(); return; }
        int minutos = Ajustes.BloquearEm;
        if (minutos == 0 || Environment.TickCount64 - ultimaAcao < minutos * 60_000L) return;

        // Só esconde a janela: um orçamento pela metade continua aberto quando a pessoa voltar
        relogio.Stop();
        new JanelaLogin(this).Show();
        Hide();
    }

    public void Desbloquear()
    {
        MarcarUso();
        relogio.Start();
        Show();
        Activate();
    }

    // ===================== Navegação =====================
    // Marca o item do menu; o próprio item abre a tela (Item_Checked)
    private void IrPara(string nome)
    {
        foreach (var item in ItensMenu.Children.OfType<RadioButton>())
        {
            if ((string)item.Content != nome) continue;
            if (item.IsChecked == true) Abrir(nome);   // já estava marcado: abre de novo
            else item.IsChecked = true;
        }
    }

    private void Item_Checked(object sender, RoutedEventArgs e) => Abrir((string)((RadioButton)sender).Content);

    private void Abrir(string nome)
    {
        Mostrar(nome switch
        {
            "Orçamentos" => new TelaOrcamentos(Mostrar),
            "Recebimentos" => new TelaRecebimentos(),
            "Agenda" => new TelaAgenda(),
            "Clientes" => new TelaClientes(),
            "Serviços" => new TelaServicos(),
            "Minha empresa" => new TelaEmpresa(),
            "Configurações" => new TelaConfig(this, Sair),
            _ => (UIElement)new TelaPainel(IrPara, AbrirOrcamento)
        });
    }

    private void Mostrar(UIElement tela) => Conteudo.Content = tela;

    // Usado pelo Painel: abre um orçamento existente ou, com null, um novo
    private void AbrirOrcamento(Orcamento? orcamento)
    {
        IrPara("Orçamentos");
        Mostrar(orcamento is null ? TelaEditor.Novo(Mostrar) : new TelaEditor(Mostrar, orcamento));
    }

    // Abre ou fecha o menu com uma animação curta
    private void AbrirMenu_Click(object sender, RoutedEventArgs e)
    {
        menuAberto = !menuAberto;
        MenuLateral.BeginAnimation(WidthProperty, new DoubleAnimation(menuAberto ? 200 : 64, TimeSpan.FromMilliseconds(180)));
    }

    private void Sair_Click(object sender, RoutedEventArgs e) => Sair();

    private void Sair()
    {
        new JanelaLogin().Show();   // abre o login antes de fechar esta janela
        Close();
    }
}