using System.Globalization;
using System.Text;

namespace Orzelo.Servicos;

// Filtra qualquer lista pelo começo do nome. Ignora acentos e maiúsculas.
public static class Filtro
{
    public static List<T> Aplicar<T>(IEnumerable<T> itens, Func<T, string> nome, string busca)
    {
        var todos = itens.ToList();
        string b = Simplificar(busca.Trim());
        if (b == "") return todos;

        var comeca = todos.Where(i => Simplificar(nome(i)).StartsWith(b, StringComparison.Ordinal)).ToList();
        return comeca.Count > 0
            ? comeca
            : todos.Where(i => Simplificar(nome(i)).Contains(b, StringComparison.Ordinal)).ToList();   // procura no meio
    }

    // "Confeitaria" e "CONFEITARIA" viram "confeitaria"; "Açougue" vira "acougue"
    private static string Simplificar(string s)
    {
        var semAcento = s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(semAcento.ToArray()).ToLowerInvariant();
    }
}

// Deixa telefone e documento no formato de sempre
public static class Formatos
{
    private static string SoDigitos(string s) => new(s.Where(char.IsAsciiDigit).ToArray());

    // "11900000000" vira "(11) 90000-0000"
    public static string Telefone(string s)
    {
        string d = SoDigitos(s);
        if (d.Length is 12 or 13 && d.StartsWith("55")) d = d[2..];   // tira o código do Brasil
        return d.Length switch
        {
            11 => $"({d[..2]}) {d[2..7]}-{d[7..]}",
            10 => $"({d[..2]}) {d[2..6]}-{d[6..]}",
            _ => s.Trim()
        };
    }

    public static bool TelefoneValido(string s) => SoDigitos(Telefone(s)).Length is 10 or 11;

    // CPF tem 11 números. CNPJ tem 14 posições e, no formato novo, pode ter letras.
    public static string Documento(string s)
    {
        string d = Limpo(s);
        if (d.Length == 11 && d.All(char.IsAsciiDigit)) return $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}";
        if (d.Length == 14) return $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}";
        return s.Trim();
    }

    // Confere só o tamanho, não se o documento existe. Vazio também vale: é opcional.
    public static bool DocumentoValido(string s)
    {
        string d = Limpo(s);
        return d.Length == 0 || d.Length == 14 || (d.Length == 11 && d.All(char.IsAsciiDigit));
    }

    private static string Limpo(string s) =>
        new(s.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
}