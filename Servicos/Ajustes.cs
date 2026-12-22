using System.Globalization;
using Orzelo.Data;

namespace Orzelo.Servicos;

// As escolhas de cada conta, sempre de quem está usando o programa
public static class Ajustes
{
    // Minutos sem mexer até bloquear. Zero = nunca.
    public static int BloquearEm
    {
        get => int.TryParse(Ler("BloquearEm", "15"), out int minutos) ? minutos : 15;
        set => Salvar("BloquearEm", value.ToString());
    }

    public static bool EsconderValores
    {
        get => Ler("EsconderValores", "Não") == "Sim";
        set => Salvar("EsconderValores", value ? "Sim" : "Não");
    }

    public static string IdiomaPdf { get => Ler("IdiomaPdf", "pt-BR"); set => Salvar("IdiomaPdf", value); }
    public static string Moeda { get => Ler("Moeda", "BRL"); set => Salvar("Moeda", value); }
    public static string Cor { get => Ler("CorMarca", "#185FA5"); set => Salvar("CorMarca", value); }

    // ----- Pix -----
    public static string PixTipo { get => Ler("PixTipo", "E-mail"); set => Salvar("PixTipo", value); }
    public static string PixChave { get => Ler("PixChave", ""); set => Salvar("PixChave", value); }
    public static string PixNome { get => Ler("PixNome", ""); set => Salvar("PixNome", value); }
    public static string PixCidade { get => Ler("PixCidade", ""); set => Salvar("PixCidade", value); }
    public static bool TemPix => PixChave != "";

    private static string Ler(string chave, string padrao) => PreferenciaRepo.Ler(Contas.IdAtual, chave, padrao);
    private static void Salvar(string chave, string valor) => PreferenciaRepo.Salvar(Contas.IdAtual, chave, valor);
}

// Escreve um valor na moeda e no idioma certos
public static class Moedas
{
    public static string Texto(decimal valor, string moeda, string idioma = "pt-BR")
    {
        var formato = (NumberFormatInfo)new CultureInfo(idioma).NumberFormat.Clone();
        formato.CurrencySymbol = moeda switch { "USD" => "US$", "EUR" => "€", _ => "R$" };
        return valor.ToString("C", formato);
    }
}