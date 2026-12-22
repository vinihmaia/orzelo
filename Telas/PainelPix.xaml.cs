using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class PainelPix : UserControl
{
    private static readonly string[] CoresProntas =
        { "#185FA5", "#0F6E56", "#993C1D", "#993556", "#534AB7", "#A32D2D", "#854F0B", "#2C2C2C" };

    public PainelPix()
    {
        InitializeComponent();
        foreach (var cor in CoresProntas)
        {
            var bolinha = new RadioButton
            {
                GroupName = "Cor", Tag = cor, ToolTip = cor, Style = (Style)FindResource("Bolinha"),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(cor))
            };
            bolinha.Click += (s, e) => SalvarCor(cor);
            Cores.Children.Add(bolinha);
        }
        MarcarCor();

        var empresa = EmpresaRepo.Ler(Contas.IdAtual);
        foreach (var tipo in Tipos.Children.OfType<RadioButton>()) tipo.IsChecked = (string)tipo.Content == Ajustes.PixTipo;
        TxtChave.Text = Ajustes.PixChave;
        TxtNome.Text = Ajustes.PixNome != "" ? Ajustes.PixNome : empresa.Nome;
        TxtCidade.Text = Ajustes.PixCidade != "" ? Ajustes.PixCidade : empresa.Cidade;
        Atualizar();
    }

    // ===================== Cor =====================
    private void UsarCor_Click(object sender, RoutedEventArgs e)
    {
        string cor = TxtCor.Text.Trim().ToUpperInvariant();
        if (!cor.StartsWith('#')) cor = "#" + cor;
        if (!Regex.IsMatch(cor, "^#[0-9A-F]{6}$"))
        {
            Escrever(MensagemCor, "O código tem # e 6 letras ou números, como #0F6E56.", "Erro");
            return;
        }
        SalvarCor(cor);
    }

    private void SalvarCor(string cor)
    {
        Ajustes.Cor = cor;
        MarcarCor();
        Escrever(MensagemCor, "Cor salva.", "Sucesso");
    }

    private void MarcarCor()
    {
        TxtCor.Text = Ajustes.Cor;
        foreach (var bolinha in Cores.Children.OfType<RadioButton>()) bolinha.IsChecked = (string)bolinha.Tag == Ajustes.Cor;
    }

    // ===================== Pix =====================
    private void Atualizar()
    {
        Situacao.Text = Ajustes.TemPix
            ? $"Pronto para usar com a chave {Ajustes.PixChave}."
            : "Cadastre sua chave para o QR Code aparecer no PDF.";
        BtnTestar.Visibility = BtnRemover.Visibility = Ajustes.TemPix ? Visibility.Visible : Visibility.Collapsed;
        Teste.Visibility = Visibility.Collapsed;
    }

    private async void Salvar_Click(object sender, RoutedEventArgs e)
    {
        string tipo = Tipos.Children.OfType<RadioButton>().First(t => t.IsChecked == true).Content as string ?? "";
        string? chave = Pix.Normalizar(tipo, TxtChave.Text);
        if (chave is null) { Avisar($"Essa chave não parece ser do tipo \"{tipo}\". Confira cada letra e número.", TxtChave); return; }
        if (TxtNome.Text.Trim() == "") { Avisar("Digite o nome de quem recebe.", TxtNome); return; }
        if (TxtCidade.Text.Trim() == "") { Avisar("Digite a cidade: o padrão do Pix exige.", TxtCidade); return; }
        if (!await SenhaCerta()) return;

        Ajustes.PixTipo = tipo;
        Ajustes.PixChave = chave;
        Ajustes.PixNome = TxtNome.Text.Trim();
        Ajustes.PixCidade = TxtCidade.Text.Trim();
        TxtChave.Text = chave;
        Atualizar();
        Escrever(Mensagem, "Pix salvo. Agora faça o teste de R$ 0,01 antes de usar com clientes.", "Sucesso");
    }

    private void Testar_Click(object sender, RoutedEventArgs e)
    {
        byte[] png = Pix.QrCode(Pix.Codigo(Ajustes.PixChave, Ajustes.PixNome, Ajustes.PixCidade, 0.01m));
        var imagem = new BitmapImage();
        imagem.BeginInit();
        imagem.CacheOption = BitmapCacheOption.OnLoad;
        imagem.StreamSource = new MemoryStream(png);
        imagem.EndInit();
        QrTeste.Source = imagem;
        Teste.Visibility = Visibility.Visible;
    }

    private async void Remover_Click(object sender, RoutedEventArgs e)
    {
        if (!await SenhaCerta()) return;
        Ajustes.PixChave = "";
        TxtChave.Text = "";
        Atualizar();
        Escrever(Mensagem, "Pix removido. Os próximos PDFs saem sem QR Code.", "Sucesso");
    }

    // Quem encontrar o programa aberto não consegue trocar a chave pela dele
    private async Task<bool> SenhaCerta()
    {
        string senha = Senha.Senha;
        if (senha == "") { Escrever(Mensagem, "Digite sua senha de entrada.", "Erro"); Senha.Focar(); return false; }

        Resultado resultado;
        IsEnabled = false;
        try { resultado = await Task.Run(() => Contas.Confirmar(senha)); }
        finally { IsEnabled = true; }
        Senha.Limpar();
        if (resultado.Ok) return true;

        Escrever(Mensagem, resultado.Espera > TimeSpan.Zero ? Contas.TextoEspera(resultado.Espera) : "Senha incorreta.", "Erro");
        Senha.Focar();
        return false;
    }

    private void Avisar(string texto, Control campo)
    {
        Escrever(Mensagem, texto, "Erro");
        campo.Focus();
    }

    private static void Escrever(TextBlock onde, string texto, string cor)
    {
        onde.Text = texto;
        onde.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}