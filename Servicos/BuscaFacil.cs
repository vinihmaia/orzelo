using System.Globalization;
using System.Text;

namespace Orzelo.Servicos;

public static class BuscaFacil
{
    // Aparecem antes de a pessoa digitar
    private static readonly string[] Comuns =
        { "Diarista e limpeza", "Eletricista", "Encanador", "Jardinagem", "Pedreiro", "Pintor" };

    // Outros jeitos de chamar o mesmo trabalho
    private static readonly Dictionary<string, string> Apelidos = new()
    {
        ["Diarista e limpeza"] = "faxina faxineira domestica",
        ["Eletricista"] = "luz fiacao",
        ["Encanador"] = "cano vazamento hidraulica bombeiro",
        ["Jardinagem"] = "jardineiro grama poda",
        ["Pedreiro"] = "obra reforma construcao",
        ["Pintor"] = "pintura parede",
        ["Assistência técnica"] = "ti informatica computador celular conserto",
        ["Sites e sistemas"] = "ti informatica programador",
        ["Salão de beleza"] = "cabeleireiro cabeleireira cabelo",
        ["Manicure"] = "unha pedicure",
        ["Costura"] = "costureira alfaiate roupa",
        ["Confeitaria"] = "bolo doce confeiteira",
        ["Buffet"] = "festa churrasco salgado",
        ["Decoração de festas"] = "balao aniversario",
        ["Marmitas"] = "comida cozinheira quentinha",
        ["Frete e mudança"] = "carreto caminhao transporte",
        ["Mecânica"] = "mecanico carro oficina",
        ["Marceneiro"] = "movel madeira carpinteiro",
        ["Serralheiro"] = "portao grade solda",
        ["Vidraceiro"] = "vidro espelho box",
        ["Refrigeração"] = "geladeira freezer",
        ["Fotografia"] = "fotografo foto",
        ["Cuidador de idosos"] = "cuidadora",
        ["Gesseiro"] = "drywall forro",
        ["Pet shop"] = "banho tosa cachorro",
        ["Aulas particulares"] = "professor professora reforco"
    };

    public static List<string> Ramos(string texto)
    {
        if (texto.Trim() == "") return Comuns.ToList();
        return Servicos.Ramos.Todos
            .Where(r => Bate(r, texto) || (Apelidos.TryGetValue(r, out var outros) && Bate(outros, texto)))
            .Take(8).ToList();
    }

    // O texto digitado é o começo da frase ou de alguma palavra dela?
    public static bool Bate(string frase, string texto)
    {
        string f = Simples(frase), t = Simples(texto);
        return f.StartsWith(t, StringComparison.Ordinal)
               || f.Split(' ', '-').Any(palavra => palavra.StartsWith(t, StringComparison.Ordinal));
    }

    // "Jardinagem É" vira "jardinagem e"
    private static string Simples(string s) => new string(s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
}