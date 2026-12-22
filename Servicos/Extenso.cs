namespace Orzelo.Servicos;

// 1.210,50 vira "mil duzentos e dez reais e cinquenta centavos"
public static class Extenso
{
    private static readonly string[] AteVinte =
    {
        "zero", "um", "dois", "três", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez", "onze", "doze",
        "treze", "quatorze", "quinze", "dezesseis", "dezessete", "dezoito", "dezenove"
    };
    private static readonly string[] Dezenas =
        { "", "", "vinte", "trinta", "quarenta", "cinquenta", "sessenta", "setenta", "oitenta", "noventa" };
    private static readonly string[] Centenas =
        { "", "cento", "duzentos", "trezentos", "quatrocentos", "quinhentos", "seiscentos", "setecentos", "oitocentos", "novecentos" };

    public static string Reais(decimal valor)
    {
        long inteiro = (long)decimal.Truncate(valor);
        int centavos = (int)Math.Round((valor - inteiro) * 100);
        var partes = new List<string>();
        if (inteiro > 0)
            partes.Add($"{Numero(inteiro)} {(inteiro == 1 ? "real" : inteiro % 1_000_000 == 0 ? "de reais" : "reais")}");
        if (centavos > 0)
            partes.Add($"{AteMil(centavos)} {(centavos == 1 ? "centavo" : "centavos")}");
        return partes.Count == 0 ? "zero real" : string.Join(" e ", partes);
    }

    private static string Numero(long n)
    {
        int milhoes = (int)(n / 1_000_000), milhares = (int)(n / 1000 % 1000), resto = (int)(n % 1000);
        var partes = new List<string>();
        if (milhoes > 0) partes.Add(milhoes == 1 ? "um milhão" : $"{AteMil(milhoes)} milhões");
        if (milhares > 0) partes.Add(Ligar(partes.Count > 0 && resto == 0, milhares, milhares == 1 ? "mil" : $"{AteMil(milhares)} mil"));
        if (resto > 0) partes.Add(Ligar(partes.Count > 0, resto, AteMil(resto)));
        return string.Join(" ", partes);
    }

    // "mil E cem", "mil E cinquenta", mas "mil duzentos e dez"
    private static string Ligar(bool temAntes, int n, string texto) =>
        temAntes && (n < 100 || n % 100 == 0) ? "e " + texto : texto;

    private static string AteMil(int n)
    {
        if (n == 100) return "cem";
        var partes = new List<string>();
        if (n >= 100) partes.Add(Centenas[n / 100]);
        n %= 100;
        if (n >= 20)
        {
            partes.Add(Dezenas[n / 10]);
            n %= 10;
        }
        if (n > 0) partes.Add(AteVinte[n]);
        return string.Join(" e ", partes);
    }
}