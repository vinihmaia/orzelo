using System.Net.Mail;
using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class JanelaLogin : Window
{
    private readonly MainWindow? bloqueada;   // a janela que ficou escondida ao bloquear, se for o caso
    private bool entrou;

    public JanelaLogin(MainWindow? bloqueada = null)
    {
        InitializeComponent();
        this.bloqueada = bloqueada;

        bool temConta = Contas.Existe();
        BtnJaTenho.Visibility = temConta ? Visibility.Visible : Visibility.Collapsed;   // no primeiro acesso não faz sentido
        Mostrar(temConta ? PainelEntrar : PainelCriar);
        ChkGuardei.Checked += (s, e) => ErroCodigo.Text = "";

        if (bloqueada != null)
        {
            TxtUsuario.Text = Contas.UsuarioAtual;
            ErroEntrar.Text = "O Orzelo bloqueou por ficar parado. Entre para continuar de onde parou.";
        }
        Loaded += (s, e) =>
        {
            if (bloqueada != null) SenhaEntrar.Focar();
            else (temConta ? TxtUsuario : TxtNovoUsuario).Focus();
        };
        Closed += (s, e) => { if (!entrou) bloqueada?.Close(); };   // fechou sem entrar: encerra tudo
    }

    // Mostra um painel e esconde os outros. Entre as etapas do cadastro, as senhas são mantidas.
    private void Mostrar(StackPanel painel, bool limparSenhas = true)
    {
        foreach (var p in new[] { PainelEntrar, PainelCriar, PainelComercio, PainelRecuperar, PainelCodigo })
            p.Visibility = p == painel ? Visibility.Visible : Visibility.Collapsed;
        CartaoPdf.Visibility = painel == PainelComercio ? Visibility.Visible : Visibility.Collapsed;

        if (limparSenhas)
            foreach (var campo in new[] { SenhaEntrar, SenhaCriar, SenhaCriar2, SenhaNova, SenhaNova2 })
                campo.Limpar();
        ErroEntrar.Text = ErroCriar.Text = ErroComercio.Text = ErroRecuperar.Text = ErroCodigo.Text = "";
    }

    // ===================== Entrar =====================
    private async void Entrar_Click(object sender, RoutedEventArgs e)
    {
        string usuario = TxtUsuario.Text.Trim(), senha = SenhaEntrar.Senha;
        if (usuario == "") { ErroEntrar.Text = "Digite seu usuário."; TxtUsuario.Focus(); return; }
        if (senha == "") { ErroEntrar.Text = "Digite sua senha."; SenhaEntrar.Focar(); return; }

        ErroEntrar.Text = "";
        var resultado = await Trabalhar(() => Contas.Entrar(usuario, senha));
        if (resultado.Ok) { AbrirSistema(); return; }

        ErroEntrar.Text = resultado.Espera > TimeSpan.Zero
            ? Contas.TextoEspera(resultado.Espera)
            : "Usuário ou senha incorretos.";   // não diz qual dos dois, para não dar pistas
        SenhaEntrar.Limpar();
        SenhaEntrar.Focar();
    }

    // ===================== Criar conta: etapa 1 (acesso) =====================
    private async void Avancar_Click(object sender, RoutedEventArgs e)
    {
        string usuario = TxtNovoUsuario.Text.Trim();
        if (usuario == "") { ErroCriar.Text = "Escolha um nome de usuário."; TxtNovoUsuario.Focus(); return; }
        if (!EmailValido(TxtEmail.Text.Trim())) { ErroCriar.Text = "Digite um e-mail válido."; TxtEmail.Focus(); return; }
        if (Problema(usuario, SenhaCriar.Senha, SenhaCriar2.Senha) is { } problema) { ErroCriar.Text = problema; return; }

        ErroCriar.Text = "";
        if (await Trabalhar(() => Contas.UsuarioExiste(usuario)))
        {
            ErroCriar.Text = "Esse usuário já existe. Escolha outro nome.";
            TxtNovoUsuario.Focus();
            return;
        }

        Mostrar(PainelComercio, limparSenhas: false);
        AtualizarPdf();
        TxtComercio.Focus();
    }

    private static bool EmailValido(string email) =>
        MailAddress.TryCreate(email, out var m) && m.Address == email && m.Host.Contains('.');

    // ===================== Criar conta: etapa 2 (comércio) =====================
    private async void Criar_Click(object sender, RoutedEventArgs e)
    {
        if (TxtComercio.Text.Trim() == "") { ErroComercio.Text = "Digite o nome do comércio."; TxtComercio.Focus(); return; }
        if (!Formatos.TelefoneValido(TxtWhats.Text)) { ErroComercio.Text = "Digite o WhatsApp com DDD."; TxtWhats.Focus(); return; }
        if (!Formatos.DocumentoValido(TxtDocumento.Text))
        {
            ErroComercio.Text = "Confira o documento: CPF tem 11 números e CNPJ tem 14 posições.";
            TxtDocumento.Focus();
            return;
        }

        await CriarConta(new Empresa
        {
            Nome = TxtComercio.Text.Trim(),
            Email = TxtEmail.Text.Trim(),
            WhatsApp = Formatos.Telefone(TxtWhats.Text),
            Ramo = CampoDoRamo.Escolhido,
            Cidade = TxtCidade.Text.Trim(),
            Documento = Formatos.Documento(TxtDocumento.Text)
        });
    }

    // "Preencher depois": guarda só o e-mail da etapa 1
    private async void Depois_Click(object sender, RoutedEventArgs e) =>
        await CriarConta(new Empresa { Email = TxtEmail.Text.Trim() });

    private async Task CriarConta(Empresa empresa)
    {
        string usuario = TxtNovoUsuario.Text.Trim(), senha = SenhaCriar.Senha;
        Exception? falha = null;
        ErroComercio.Text = "";

        string? codigo = await Trabalhar(() =>
        {
            string? novo = Contas.Criar(usuario, senha);
            if (novo != null)
            {
                // Se só esta parte falhar, a conta já existe: o código precisa aparecer mesmo assim
                try { EmpresaRepo.Salvar(Contas.IdAtual, empresa); }
                catch (Exception ex) { falha = ex; }
            }
            return novo;
        });

        if (codigo is null)
        {
            Mostrar(PainelCriar, limparSenhas: false);
            ErroCriar.Text = "Esse usuário já existe. Escolha outro nome.";
            return;
        }
        MostrarCodigo(codigo);
        if (falha != null) App.MostrarErro(falha);
    }

    private void VoltarEtapa_Click(object sender, RoutedEventArgs e) => Mostrar(PainelCriar, limparSenhas: false);

    private void Comercio_TextChanged(object sender, TextChangedEventArgs e) => AtualizarPdf();
    private void Ramo_Mudou(object? sender, EventArgs e) => AtualizarPdf();
    private void TxtWhats_LostFocus(object sender, RoutedEventArgs e) => TxtWhats.Text = Formatos.Telefone(TxtWhats.Text);
    private void TxtDocumento_LostFocus(object sender, RoutedEventArgs e) => TxtDocumento.Text = Formatos.Documento(TxtDocumento.Text);

    // Atualiza a prévia do topo do PDF enquanto a pessoa digita
    private void AtualizarPdf()
    {
        string nome = TxtComercio.Text.Trim();
        if (nome == "") nome = "Nome do comércio";
        PdfNome.Text = nome;
        PdfIniciais.Text = string.Concat(nome.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpper(p[0])));

        var dados = new[] { CampoDoRamo.Escolhido, TxtCidade.Text.Trim(), TxtWhats.Text.Trim(), TxtEmail.Text.Trim(), TxtDocumento.Text.Trim() };
        PdfDados.Text = string.Join(" · ", dados.Where(d => d != ""));
    }

    // ===================== Recuperar acesso =====================
    private async void Trocar_Click(object sender, RoutedEventArgs e)
    {
        string usuario = TxtUsuarioRec.Text.Trim(), codigo = TxtCodigo.Text, senha = SenhaNova.Senha;
        if (usuario == "") { ErroRecuperar.Text = "Digite seu usuário."; TxtUsuarioRec.Focus(); return; }
        if (codigo.Trim() == "") { ErroRecuperar.Text = "Digite o código de recuperação."; TxtCodigo.Focus(); return; }
        if (Problema(usuario, senha, SenhaNova2.Senha) is { } problema) { ErroRecuperar.Text = problema; return; }

        ErroRecuperar.Text = "";
        string? novoCodigo = await Trabalhar(() => Contas.TrocarSenha(usuario, codigo, senha));
        if (novoCodigo is null) { ErroRecuperar.Text = "Usuário ou código incorretos. Confira e tente de novo."; TxtCodigo.Focus(); return; }
        MostrarCodigo(novoCodigo);   // o código antigo deixa de valer
    }

    // ===================== Usados por todos =====================
    private static string? Problema(string usuario, string senha, string repetida) =>
        Contas.ProblemaSenha(usuario, senha) ?? (senha != repetida ? "As duas senhas estão diferentes." : null);

    // Faz o trabalho pesado fora da tela, com o logo girando, para a janela não travar
    private async Task<T> Trabalhar<T>(Func<T> tarefa)
    {
        Direita.IsEnabled = false;
        Logo.Girar();
        try { return await Task.Run(tarefa); }
        finally
        {
            Logo.Parar();
            Direita.IsEnabled = true;
        }
    }

    private void MostrarCodigo(string codigo)
    {
        TxtCodigoNovo.Text = codigo;
        ChkGuardei.IsChecked = false;
        Mostrar(PainelCodigo);
    }

    private void Copiar_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(TxtCodigoNovo.Text); }
        catch { ErroCodigo.Text = "Não consegui copiar. Selecione o código e use Ctrl + C."; }
    }

    private void Continuar_Click(object sender, RoutedEventArgs e)
    {
        if (ChkGuardei.IsChecked != true) { ErroCodigo.Text = "Guarde o código e marque a caixinha para continuar."; return; }
        AbrirSistema();
    }

    private void IrParaCriar_Click(object sender, RoutedEventArgs e)
    {
        Mostrar(PainelCriar);
        TxtNovoUsuario.Focus();
    }

    private void Esqueci_Click(object sender, RoutedEventArgs e)
    {
        TxtUsuarioRec.Text = TxtUsuario.Text;   // aproveita o que já foi digitado
        Mostrar(PainelRecuperar);
        (TxtUsuarioRec.Text == "" ? TxtUsuarioRec : TxtCodigo).Focus();
    }

    private void Voltar_Click(object sender, RoutedEventArgs e)
    {
        Mostrar(PainelEntrar);
        TxtUsuario.Focus();
    }

    private void AbrirSistema()
    {
        // Mesma pessoa voltando do bloqueio: mostra a janela como estava
        if (bloqueada != null && bloqueada.ContaId == Contas.IdAtual)
        {
            entrou = true;
            bloqueada.Desbloquear();
            Close();
            return;
        }

        try { new MainWindow().Show(); }
        catch (Exception ex)
        {
            // Fecha a janela que não terminou de abrir. Sem isso, o programa ficava preso em segundo plano.
            foreach (var janela in Application.Current.Windows.OfType<MainWindow>().Where(j => j != bloqueada).ToList())
                janela.Close();
            App.MostrarErro(ex);
            return;
        }
        entrou = true;
        bloqueada?.Close();   // entrou outra pessoa: a sessão antiga termina
        Close();
    }
}