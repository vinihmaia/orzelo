using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Orzelo.Data;

namespace Orzelo.Servicos;

// Tema claro ou escuro. As cores claras ficam no App.xaml; no escuro,
// a janela ganha cores próprias com os mesmos nomes, e elas têm prioridade.
public static class Tema
{
    public static bool Escuro { get; private set; }

    private static readonly Dictionary<string, string> CoresEscuras = new()
    {
        ["Fundo"] = "#15181C",
        ["FundoCartao"] = "#21262C",
        ["FundoCampo"] = "#2A3037",
        ["AzulFraco"] = "#1D3A57",
        ["Destaque"] = "#85B7EB",
        ["Texto"] = "#E8EBEE",
        ["TextoSuave"] = "#A9B3BD",
        ["Borda"] = "#3D464F",
        ["Erro"] = "#F09595",
        ["Sucesso"] = "#5DCAA5"
    };

    public static void Carregar() => Escuro = PreferenciaRepo.Ler(Contas.IdAtual, "Tema", "Claro") == "Escuro";

    public static void Trocar(Window janela)
    {
        Escuro = !Escuro;
        PreferenciaRepo.Salvar(Contas.IdAtual, "Tema", Escuro ? "Escuro" : "Claro");
        Aplicar(janela);
    }

    public static void Aplicar(Window janela)
    {
        foreach (var (nome, cor) in CoresEscuras)
        {
            if (Escuro) janela.Resources[nome] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(cor));
            else janela.Resources.Remove(nome);   // sem a cor da janela, volta a valer a do App.xaml
        }

        // Pede ao Windows a barra de título escura (20 = "modo escuro" da barra)
        int escura = Escuro ? 1 : 0;
        DwmSetWindowAttribute(new WindowInteropHelper(janela).EnsureHandle(), 20, ref escura, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr janela, int atributo, ref int valor, int tamanho);
}