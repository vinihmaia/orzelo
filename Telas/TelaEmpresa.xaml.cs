using System.Net.Mail;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public partial class TelaEmpresa : UserControl
{
    public TelaEmpresa()
    {
        InitializeComponent();
        var e = EmpresaRepo.Ler(Contas.IdAtual);
        TxtNome.Text = e.Nome;
        TxtWhats.Text = e.WhatsApp;
        TxtEmail.Text = e.Email;
        TxtCidade.Text = e.Cidade;
        TxtDocumento.Text = e.Documento;
        CampoDoRamo.Definir(e.Ramo);
        TxtValidade.Text = Condicoes.Validade(Contas.IdAtual).ToString();
        TxtPagamento.Text = Condicoes.Pagamento(Contas.IdAtual);
        MostrarLogo();
    }

    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        string email = TxtEmail.Text.Trim();
        if (TxtNome.Text.Trim() == "") { Avisar("Digite o nome do comércio.", TxtNome); return; }
        if (!Formatos.TelefoneValido(TxtWhats.Text)) { Avisar("Digite o WhatsApp com DDD.", TxtWhats); return; }
        if (!MailAddress.TryCreate(email, out var m) || m.Address != email || !m.Host.Contains('.'))
        {
            Avisar("Digite um e-mail válido.", TxtEmail);
            return;
        }
        if (!Formatos.DocumentoValido(TxtDocumento.Text))
        {
            Avisar("Confira o documento: CPF tem 11 números e CNPJ tem 14 posições.", TxtDocumento);
            return;
        }
        if (!int.TryParse(TxtValidade.Text.Trim(), out int dias) || dias is < 1 or > 365)
        {
            Avisar("A validade precisa ser de 1 a 365 dias.", TxtValidade);
            return;
        }

        EmpresaRepo.Salvar(Contas.IdAtual, new Empresa
        {
            Nome = TxtNome.Text.Trim(), Email = email, WhatsApp = Formatos.Telefone(TxtWhats.Text),
            Ramo = CampoDoRamo.Escolhido, Cidade = TxtCidade.Text.Trim(), Documento = Formatos.Documento(TxtDocumento.Text)
        });
        Condicoes.Salvar(Contas.IdAtual, dias, TxtPagamento.Text.Trim());
        Escrever("Dados salvos!", "Sucesso");
    }

    // ----- Logo -----
    private void EscolherLogo_Click(object sender, RoutedEventArgs e)
    {
        var dialogo = new OpenFileDialog { Title = "Escolher logo", Filter = "Imagens (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dialogo.ShowDialog() != true) return;
        try
        {
            LogoEmpresa.Salvar(Contas.IdAtual, dialogo.FileName);
            MostrarLogo();
            Escrever("Logo salvo!", "Sucesso");
        }
        catch { Escrever("Não consegui abrir essa imagem. Tente um arquivo PNG ou JPG.", "Erro"); }
    }

    private void RemoverLogo_Click(object sender, RoutedEventArgs e)
    {
        LogoEmpresa.Remover(Contas.IdAtual);
        MostrarLogo();
        Escrever("Logo removido.", "Sucesso");
    }

    private void MostrarLogo()
    {
        var logo = LogoEmpresa.Ler(Contas.IdAtual);
        ImagemLogo.Source = logo;
        SemLogo.Visibility = logo is null ? Visibility.Visible : Visibility.Collapsed;
        BtnRemover.Visibility = logo is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // ----- Mensagens e formatos -----
    private void Avisar(string texto, Control campo)
    {
        Escrever(texto, "Erro");
        campo.Focus();
    }

    // cor = nome de uma cor do tema ("Erro" ou "Sucesso")
    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }

    private void TxtWhats_LostFocus(object sender, RoutedEventArgs e) => TxtWhats.Text = Formatos.Telefone(TxtWhats.Text);
    private void TxtDocumento_LostFocus(object sender, RoutedEventArgs e) => TxtDocumento.Text = Formatos.Documento(TxtDocumento.Text);
}