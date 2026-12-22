using System.Globalization;
using System.Net.Mail;
using System.Text;
using QRCoder;

namespace Orzelo.Servicos;

// Monta o Pix "copia e cola" no padrão do Banco Central (BR Code) e desenha o QR Code.
// É feito aqui no computador: nenhum banco participa, e o programa não sabe se foi pago.
public static class Pix
{
    // Deixa a chave no formato oficial. Devolve null se ela não for válida.
    public static string? Normalizar(string tipo, string chave)
    {
        string c = chave.Trim();
        switch (tipo)
        {
            case "E-mail":
                c = c.ToLowerInvariant();
                bool certo = c.Length <= 77 && c.All(char.IsAscii)
                             && MailAddress.TryCreate(c, out var m) && m.Address == c && m.Host.Contains('.');
                return certo ? c : null;

            case "Celular":
                string d = new(c.Where(char.IsAsciiDigit).ToArray());
                if (d.Length == 13 && d.StartsWith("55")) d = d[2..];
                return d.Length == 11 ? "+55" + d : null;

            case "CPF ou CNPJ":
                string doc = new(c.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
                return CpfValido(doc) || CnpjValido(doc) ? doc : null;

            default:   // chave aleatória
                return Guid.TryParse(c, out var g) ? g.ToString() : null;
        }
    }

    // Os dois últimos números de um CPF ou CNPJ são uma conta feita com os outros.
    // Se a conta não bate, algum número foi digitado errado.
    private static bool CpfValido(string s) =>
        s.Length == 11 && s.All(char.IsAsciiDigit) && s.Distinct().Count() > 1
        && Digito(s[..9], new[] { 10, 9, 8, 7, 6, 5, 4, 3, 2 }) == s[9]
        && Digito(s[..10], new[] { 11, 10, 9, 8, 7, 6, 5, 4, 3, 2 }) == s[10];

    private static bool CnpjValido(string s) =>
        s.Length == 14 && s.Distinct().Count() > 1
        && Digito(s[..12], new[] { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 }) == s[12]
        && Digito(s[..13], new[] { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 }) == s[13];

    private static char Digito(string s, int[] pesos)
    {
        int resto = s.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11;   // no CNPJ novo, letras também entram na conta
        return (char)('0' + (resto < 2 ? 0 : 11 - resto));
    }

    // O texto "copia e cola". Cada campo tem: número, tamanho e conteúdo.
    public static string Codigo(string chave, string nome, string cidade, decimal valor)
    {
        string conta = Campo("00", "br.gov.bcb.pix") + Campo("01", chave);
        string texto =
            Campo("00", "01") +                                 // versão do padrão
            Campo("26", conta) +                                // é um Pix, para esta chave
            Campo("52", "0000") +                               // tipo de comércio: não informado
            Campo("53", "986") +                                // moeda: real
            (valor > 0 ? Campo("54", valor.ToString("0.00", CultureInfo.InvariantCulture)) : "") +
            Campo("58", "BR") +
            Campo("59", Limpar(nome, 25)) +
            Campo("60", Limpar(cidade, 15)) +
            Campo("62", Campo("05", "***")) +                   // *** = sem identificador
            "6304";
        return texto + Verificador(texto);
    }

    private static string Campo(string numero, string conteudo) => $"{numero}{conteudo.Length:00}{conteudo}";

    // O padrão pede nome e cidade sem acento e com tamanho máximo
    private static string Limpar(string s, int maximo)
    {
        var letras = s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '.' or '-');
        string limpo = new string(letras.ToArray()).Trim().ToUpperInvariant();
        return limpo.Length > maximo ? limpo[..maximo].Trim() : limpo;
    }

    // CRC16: 4 letras no final que deixam o banco perceber se algo foi alterado
    private static string Verificador(string texto)
    {
        int crc = 0xFFFF;
        foreach (byte b in Encoding.ASCII.GetBytes(texto))
        {
            crc ^= b << 8;
            for (int i = 0; i < 8; i++)
                crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
        }
        return crc.ToString("X4");
    }

    public static byte[] QrCode(string codigo)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(codigo, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(dados).GetGraphic(10);
    }
}