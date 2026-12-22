using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using Orzelo.Data;

namespace Orzelo.Servicos;

// Dois tipos de cópia:
// 1) Backup com senha (.orzelo): banco, fotos e logos. Abre em qualquer computador com a senha.
// 2) Cópia automática do dia: só o banco. Serve para desfazer um engano neste computador.
public static class Backup
{
    private const int Iteracoes = 600_000;
    private const int CopiasGuardadas = 10;
    private const int TamanhoCabecalho = 8 + 4 + 16 + 12;   // marca + iterações + sal + número único
    private const int TamanhoSelo = 16;
    private static readonly byte[] Marca = "ORZELO01"u8.ToArray();
    private static readonly string[] Pastas = { "logos", "fotos" };

    public static string PastaCopias => Path.Combine(Banco.Pasta, "backups");

    // ===================== Backup com senha =====================
    public static void Salvar(string destino, string senha)
    {
        byte[] conteudo = Empacotar();
        byte[] sal = RandomNumberGenerator.GetBytes(16), unico = RandomNumberGenerator.GetBytes(12);
        byte[] cabecalho = [.. Marca, .. BitConverter.GetBytes(Iteracoes), .. sal, .. unico];
        byte[] cifrado = new byte[conteudo.Length], selo = new byte[TamanhoSelo];

        // AES-GCM: embaralha e "sela". Se um único byte mudar depois, o arquivo não abre.
        using (var aes = new AesGcm(Derivar(senha, sal, Iteracoes), TamanhoSelo))
            aes.Encrypt(unico, conteudo, cifrado, selo, cabecalho);

        string provisorio = destino + ".tmp";
        using (var f = File.Create(provisorio))
        {
            f.Write(cabecalho);
            f.Write(selo);
            f.Write(cifrado);
        }
        File.Move(provisorio, destino, overwrite: true);
    }

    public static void Restaurar(string origem, string senha)
    {
        using var zip = new ZipArchive(new MemoryStream(Decifrar(File.ReadAllBytes(origem), senha)));
        byte[] banco = LerEntrada(zip, "orzelo.db"), chave = LerEntrada(zip, "chave");
        Banco.Conferir(banco, chave);   // se não servir, para aqui e nada muda

        GuardarAtual(comFotos: true);
        Banco.Trocar(banco, chave);
        foreach (var item in zip.Entries.Where(e => Pastas.Any(p => e.FullName.StartsWith(p + "/")) && e.Name != ""))
        {
            string destino = Path.GetFullPath(Path.Combine(Banco.Pasta, item.FullName));
            // Impede que um arquivo malicioso grave fora da pasta do Orzelo
            if (!destino.StartsWith(Banco.Pasta + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            item.ExtractToFile(destino, overwrite: true);
        }
    }

    // Tudo em um zip na memória: nada sem criptografia passa pelo disco
    private static byte[] Empacotar()
    {
        using var memoria = new MemoryStream();
        using (var zip = new ZipArchive(memoria, ZipArchiveMode.Create, leaveOpen: true))
        {
            Adicionar(zip, "orzelo.db", Banco.LerArquivo());
            Adicionar(zip, "chave", Cofre.Chave);
            foreach (var pasta in Pastas.Select(p => Path.Combine(Banco.Pasta, p)).Where(Directory.Exists))
                foreach (var arquivo in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories))
                    Adicionar(zip, Path.GetRelativePath(Banco.Pasta, arquivo).Replace('\\', '/'), File.ReadAllBytes(arquivo));
        }
        return memoria.ToArray();
    }

    private static void Adicionar(ZipArchive zip, string nome, byte[] conteudo)
    {
        using var s = zip.CreateEntry(nome, CompressionLevel.Fastest).Open();
        s.Write(conteudo);
    }

    private static byte[] LerEntrada(ZipArchive zip, string nome)
    {
        var item = zip.GetEntry(nome) ?? throw new FormatException("Esse backup está incompleto.");
        using var s = item.Open();
        using var memoria = new MemoryStream();
        s.CopyTo(memoria);
        return memoria.ToArray();
    }

    private static byte[] Decifrar(byte[] arquivo, string senha)
    {
        if (arquivo.Length <= TamanhoCabecalho + TamanhoSelo || !arquivo.AsSpan(0, 8).SequenceEqual(Marca))
            throw new FormatException("Esse arquivo não é um backup do Orzelo.");

        int iteracoes = BitConverter.ToInt32(arquivo, 8);
        if (iteracoes is < 100_000 or > 10_000_000) throw new FormatException("Esse backup está danificado.");

        byte[] sal = arquivo[12..28], unico = arquivo[28..40];
        byte[] conteudo = new byte[arquivo.Length - TamanhoCabecalho - TamanhoSelo];
        using var aes = new AesGcm(Derivar(senha, sal, iteracoes), TamanhoSelo);
        try
        {
            aes.Decrypt(unico, arquivo.AsSpan(TamanhoCabecalho + TamanhoSelo), arquivo.AsSpan(TamanhoCabecalho, TamanhoSelo),
                conteudo, arquivo.AsSpan(0, TamanhoCabecalho));
        }
        catch (CryptographicException) { throw new FormatException("Senha do backup errada, ou arquivo danificado."); }
        return conteudo;
    }

    private static byte[] Derivar(string senha, byte[] sal, int iteracoes) =>
        Rfc2898DeriveBytes.Pbkdf2(senha, sal, iteracoes, HashAlgorithmName.SHA256, 32);

    // ===================== Cópias neste computador =====================
    // Uma por dia de uso, guardando as 10 últimas. Continuam criptografadas com a chave do Windows.
    public static void CopiaDoDia()
    {
        string pasta = Path.Combine(PastaCopias, $"auto-{DateTime.Today:yyyy-MM-dd}");
        if (File.Exists(Path.Combine(pasta, "orzelo.db"))) return;   // a de hoje já existe
        Copiar(pasta);

        foreach (var antiga in Directory.GetDirectories(PastaCopias, "auto-*").OrderByDescending(p => p).Skip(CopiasGuardadas))
            Directory.Delete(antiga, recursive: true);
    }

    public static void RestaurarCopia(string arquivoDb)
    {
        string pasta = Path.GetDirectoryName(arquivoDb)!;
        string arquivoChave = Path.Combine(pasta, "chave.bin");
        if (!File.Exists(arquivoChave)) throw new FormatException("Escolha o orzelo.db que está dentro de uma pasta de cópia.");

        byte[] banco = File.ReadAllBytes(arquivoDb), chave = Cofre.LerProtegida(arquivoChave);
        Banco.Conferir(banco, chave);

        // As cópias do dia não têm fotos: nesse caso, as fotos atuais continuam onde estão
        var comFotos = Pastas.Where(p => Directory.Exists(Path.Combine(pasta, p))).ToList();
        GuardarAtual(comFotos.Count > 0);
        Banco.Trocar(banco, chave);
        foreach (var p in comFotos) CopiarPasta(Path.Combine(pasta, p), Path.Combine(Banco.Pasta, p));
    }

    // Depois de excluir uma conta: apaga as cópias que ainda teriam os dados dela e começa de novo
    public static void Recomecar()
    {
        if (Directory.Exists(PastaCopias)) Directory.Delete(PastaCopias, recursive: true);
        CopiaDoDia();
    }

    // Antes de restaurar, guarda como estava
    private static void GuardarAtual(bool comFotos)
    {
        string pasta = Path.Combine(PastaCopias, $"antes-{DateTime.Now:yyyyMMdd-HHmmss}");
        Copiar(pasta);
        if (!comFotos) return;
        foreach (var p in Pastas.Where(p => Directory.Exists(Path.Combine(Banco.Pasta, p))))
            Directory.Move(Path.Combine(Banco.Pasta, p), Path.Combine(pasta, p));
    }

    private static void Copiar(string pasta)
    {
        Directory.CreateDirectory(pasta);
        File.Copy(Cofre.Arquivo, Path.Combine(pasta, "chave.bin"), overwrite: true);
        string provisorio = Path.Combine(pasta, "orzelo.tmp");
        File.WriteAllBytes(provisorio, Banco.LerArquivo());
        File.Move(provisorio, Path.Combine(pasta, "orzelo.db"), overwrite: true);
    }

    private static void CopiarPasta(string origem, string destino)
    {
        foreach (var arquivo in Directory.GetFiles(origem, "*", SearchOption.AllDirectories))
        {
            string novo = Path.Combine(destino, Path.GetRelativePath(origem, arquivo));
            Directory.CreateDirectory(Path.GetDirectoryName(novo)!);
            File.Copy(arquivo, novo, overwrite: true);
        }
    }
}