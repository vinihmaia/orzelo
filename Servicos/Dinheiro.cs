using System.Globalization;

namespace Orzelo.Servicos;

// Tudo o que envolve valores em reais
public static class Dinheiro
{
    private static readonly CultureInfo BR = new("pt-BR");

    public static string Texto(decimal v) => v.ToString("C", BR);                    // R$ 1.234,56
    public static string Campo(decimal v) => v == 0 ? "" : v.ToString("N2", BR);     // 1.234,56 (para editar)

    public static long Centavos(decimal reais) => (long)Math.Round(reais * 100);
    public static decimal Reais(long centavos) => centavos / 100m;

    // Aceita "45", "45,5", "45.50", "1.500", "R$ 1.234,56"...
    public static bool Ler(string texto, out decimal valor)
    {
        string t = texto.Replace("R$", "").Replace(" ", "").Replace("\u00A0", "");

        // "45.50" tem um ponto e até 2 casas: a pessoa quis dizer 45,50. Já "1.500" é mil e quinhentos.
        bool pontoDecimal = !t.Contains(',') && t.Count(c => c == '.') == 1 && t.Length - t.IndexOf('.') <= 3;
        if (pontoDecimal) t = t.Replace('.', ',');

        if (!decimal.TryParse(t, NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands, BR, out valor)) return false;
        valor = Math.Round(valor, 2);
        return valor <= 10_000_000;
    }
}