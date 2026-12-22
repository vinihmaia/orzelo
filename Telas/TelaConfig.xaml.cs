using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class TelaConfig : UserControl
{
    private readonly Window janela;   // para trocar o tema
    private readonly Action sair;     // volta para o login
    private readonly PainelBackup painelBackup;

    public TelaConfig(Window janela, Action sair)
    {
        InitializeComponent();
        this.janela = janela;
        this.sair = sair;

        // A seção Backup é um controle próprio: entra na lista logo antes de Suporte
        painelBackup = new PainelBackup(sair) { Visibility = Visibility.Collapsed };
        ((Panel)PainelSuporte.Parent).Children.Add(painelBackup);
        var item = new RadioButton { Content = "Backup", Tag = "\uE74E", Style = (Style)FindResource("ItemSecao") };
        item.Checked += Secao_Checked;
        Secoes.Children.Insert(Secoes.Children.Count - 1, item);

        TemaClaro.IsChecked = !Tema.Escuro;
        TemaEscuro.IsChecked = Tema.Escuro;
        Marcar(Tempos, Ajustes.BloquearEm.ToString());
        Marcar(Idiomas, Ajustes.IdiomaPdf);
        Marcar(Moedas, Ajustes.Moeda);
        MostrarExemplo();
        AtualizarBotaoEsconder();
        Acessos.ItemsSource = Contas.UltimosAcessos(6);
        QuemEntrou.Text = $"Você entrou como {Contas.UsuarioAtual}.";
        TxtValidade.Text = Condicoes.Validade(Contas.IdAtual).ToString();
        TxtPagamento.Text = Condicoes.Pagamento(Contas.IdAtual);
        Versao.Text = $"Orzelo, versão {typeof(TelaConfig).Assembly.GetName().Version?.ToString(3)}";

        // Mostra a força enquanto a pessoa digita, com a senha escondida ou visível
        SenhaNova.AddHandler(PasswordBox.PasswordChangedEvent, new RoutedEventHandler((s, e) => MostrarForca()));
        SenhaNova.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => MostrarForca()));

        ((RadioButton)Secoes.Children[0]).IsChecked = true;
    }

    // ===================== Seções =====================
    private void Secao_Checked(object sender, RoutedEventArgs e)
    {
        string nome = (string)((RadioButton)sender).Content;
        PainelAparencia.Visibility = Ver(nome == "Aparência");
        PainelSeguranca.Visibility = Ver(nome == "Segurança");
        PainelConta.Visibility = Ver(nome == "Conta");
        PainelOrcamentos.Visibility = Ver(nome == "Orçamentos");
        PainelIdioma.Visibility = Ver(nome == "Idioma e moeda");
        PainelSuporte.Visibility = Ver(nome == "Suporte");
        painelBackup.Visibility = Ver(nome == "Backup");
        Mensagem.Text = "";
    }

    private static Visibility Ver(bool sim) => sim ? Visibility.Visible : Visibility.Collapsed;

    // Marca a opção cujo Tag é igual ao valor salvo
    private static void Marcar(Panel opcoes, string valor)
    {
        foreach (var opcao in opcoes.Children.OfType<RadioButton>())
            opcao.IsChecked = (string)opcao.Tag == valor;
    }

    // ===================== Aparência =====================
    private void Tema_Click(object sender, RoutedEventArgs e)
    {
        if (Tema.Escuro != (TemaEscuro.IsChecked == true)) Tema.Trocar(janela);
    }

    // ===================== Segurança =====================
    private void Tempo_Click(object sender, RoutedEventArgs e)
    {
        Ajustes.BloquearEm = int.Parse((string)((RadioButton)sender).Tag);
        Escrever("Preferência salva.", "Sucesso");
    }

    private void Esconder_Click(object sender, RoutedEventArgs e)
    {
        Ajustes.EsconderValores = !Ajustes.EsconderValores;
        AtualizarBotaoEsconder();
        Escrever(Ajustes.EsconderValores ? "Valores do Painel escondidos." : "Valores do Painel visíveis.", "Sucesso");
    }

    private void AtualizarBotaoEsconder() =>
        BtnEsconder.Content = Ajustes.EsconderValores ? "Mostrar valores" : "Esconder valores";

    // ===================== Conta =====================
    private void MostrarForca()
    {
        string senha = SenhaNova.Senha;
        if (senha == "") { Forca.Text = ""; return; }
        if (Contas.ProblemaSenha(Contas.UsuarioAtual, senha) is { } problema)
        {
            Forca.Text = problema;
            Forca.SetResourceReference(TextBlock.ForegroundProperty, "Erro");
            return;
        }
        // Tamanho conta mais do que símbolos: uma frase é forte e fácil de lembrar
        int tipos = new[] { senha.Any(char.IsLower), senha.Any(char.IsUpper), senha.Any(char.IsDigit), senha.Any(c => !char.IsLetterOrDigit(c)) }
            .Count(tem => tem);
        bool forte = senha.Length >= 14 || (senha.Length >= 11 && tipos >= 3);
        Forca.Text = forte ? "Senha forte." : "Senha razoável. Uma frase com 3 ou 4 palavras é melhor.";
        Forca.SetResourceReference(TextBlock.ForegroundProperty, forte ? "Sucesso" : "TextoSuave");
    }

    private async void TrocarSenha_Click(object sender, RoutedEventArgs e)
    {
        string nova = SenhaNova.Senha;
        if (Contas.ProblemaSenha(Contas.UsuarioAtual, nova) is { } problema) { Escrever(problema, "Erro"); SenhaNova.Focar(); return; }
        if (nova != SenhaNova2.Senha) { Escrever("As duas senhas novas estão diferentes.", "Erro"); SenhaNova2.Focar(); return; }
        if (!await SenhaCerta(SenhaAtual)) return;

        MostrarCodigo(await Task.Run(() => Contas.TrocarSenhaAtual(nova)));
        Escrever("Senha trocada. Guarde o novo código, que está no topo.", "Sucesso");
    }

    private async void GerarCodigo_Click(object sender, RoutedEventArgs e)
    {
        string senha = SenhaCodigo.Senha;
        if (!await SenhaCerta(SenhaCodigo)) return;
        MostrarCodigo(await Task.Run(() => Contas.GerarCodigo(senha)));
        Escrever("Código novo gerado. Ele está no topo.", "Sucesso");
    }

    private void MostrarCodigo(string codigo)
    {
        foreach (var campo in new[] { SenhaAtual, SenhaNova, SenhaNova2, SenhaCodigo, SenhaExcluir }) campo.Limpar();
        CodigoNovo.Text = codigo;
        CartaoCodigo.Visibility = Visibility.Visible;
        CartaoCodigo.BringIntoView();
    }

    private async void Excluir_Click(object sender, RoutedEventArgs e)
    {
        if (!TxtConfirma.Text.Trim().Equals(Contas.UsuarioAtual, StringComparison.CurrentCultureIgnoreCase))
        {
            Escrever("O usuário digitado não confere.", "Erro");
            TxtConfirma.Focus();
            return;
        }
        if (!await SenhaCerta(SenhaExcluir)) return;

        var resposta = MessageBox.Show(
            $"Última confirmação: excluir a conta \"{Contas.UsuarioAtual}\" e TODOS os dados dela?\n\n" +
            "As cópias automáticas também serão apagadas. Se quiser guardar algo, clique em Não e faça um backup antes.\n\n" +
            "Não dá para desfazer.",
            "Excluir conta", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (resposta != MessageBoxResult.Yes) return;

        Contas.ExcluirAtual();
        try { Backup.Recomecar(); }   // as cópias antigas ainda teriam os dados desta conta
        catch (Exception ex) { App.MostrarErro(ex); }
        sair();
    }

    // Confere a senha digitada no campo. Devolve true só se estiver certa.
    private async Task<bool> SenhaCerta(CampoSenha campo)
    {
        string senha = campo.Senha;
        if (senha == "") { Escrever("Digite sua senha atual.", "Erro"); campo.Focar(); return false; }

        Resultado resultado;
        IsEnabled = false;
        try { resultado = await Task.Run(() => Contas.Confirmar(senha)); }
        finally { IsEnabled = true; }
        if (resultado.Ok) return true;

        Escrever(resultado.Espera > TimeSpan.Zero ? Contas.TextoEspera(resultado.Espera) : "Senha incorreta.", "Erro");
        campo.Limpar();
        campo.Focar();
        return false;
    }

    // ===================== Orçamentos =====================
    private void SalvarCondicoes_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtValidade.Text.Trim(), out int dias) || dias is < 1 or > 365)
        {
            Escrever("A validade precisa ser de 1 a 365 dias.", "Erro");
            TxtValidade.Focus();
            return;
        }
        Condicoes.Salvar(Contas.IdAtual, dias, TxtPagamento.Text.Trim());
        Escrever("Condições salvas.", "Sucesso");
    }

    // ===================== Idioma e moeda =====================
    private void Idioma_Click(object sender, RoutedEventArgs e)
    {
        Ajustes.IdiomaPdf = (string)((RadioButton)sender).Tag;
        MostrarExemplo();
        Escrever("Idioma do PDF salvo.", "Sucesso");
    }

    private void Moeda_Click(object sender, RoutedEventArgs e)
    {
        Ajustes.Moeda = (string)((RadioButton)sender).Tag;
        MostrarExemplo();
        Escrever("Moeda do PDF salva.", "Sucesso");
    }

    private void MostrarExemplo()
    {
        var cultura = new CultureInfo(Ajustes.IdiomaPdf);
        var (titulo, valido) = Ajustes.IdiomaPdf switch
        {
            "en-US" => ("Quote", "Valid until"),
            "es-ES" => ("Presupuesto", "Válido hasta"),
            _ => ("Orçamento", "Válido até")
        };
        var formato = (NumberFormatInfo)cultura.NumberFormat.Clone();
        formato.CurrencySymbol = Ajustes.Moeda switch { "USD" => "US$", "EUR" => "€", _ => "R$" };

        ExemploTitulo.Text = $"{titulo} 0001";
        ExemploValido.Text = $"{valido} {DateTime.Today.AddDays(15).ToString("d", cultura)}";
        ExemploValor.Text = 1210m.ToString("C", formato);
    }

    // ===================== Suporte e mensagens =====================
    private void Link_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo { FileName = (string)((Button)sender).Tag, UseShellExecute = true }); }
        catch { Escrever("Não consegui abrir o navegador.", "Erro"); }
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}