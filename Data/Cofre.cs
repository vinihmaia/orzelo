using System.IO;
using System.Security.Cryptography;

namespace Orzelo.Data;

// O banco existe, mas a chave deste Windows não abre
public class BancoTrancado : Exception
{
    public BancoTrancado() : base("Este banco de dados foi criado em outro Windows ou a chave dele se perdeu.") { }
}

// Guarda a chave que abre o banco. Ela é sorteada, e o Windows a protege
// de um jeito que só o seu usuário, neste computador, consegue ler.
public static class Cofre
{
    private static readonly byte[] Extra = "Orzelo"u8.ToArray();
    private static byte[]? chave;

    public static string Arquivo => Path.Combine(Banco.Pasta, "chave.bin");
    public static bool Existe => File.Exists(Arquivo);

    public static byte[] Chave => chave ?? throw new InvalidOperationException("A chave do banco ainda não foi carregada.");
    public static string Senha => Formatar(Chave);

    // "raw:" avisa o SQLite que já é a chave pronta, e não uma senha digitada
    public static string Formatar(byte[] c) => "raw:" + Convert.ToHexString(c);

    public static void Carregar() => chave = LerProtegida(Arquivo);

    public static void CriarNova() => Adotar(RandomNumberGenerator.GetBytes(32));

    // Passa a usar esta chave (nova, ou vinda de um backup)
    public static void Adotar(byte[] nova)
    {
        Directory.CreateDirectory(Banco.Pasta);
        string provisorio = Arquivo + ".tmp";
        File.WriteAllBytes(provisorio, ProtectedData.Protect(nova, Extra, DataProtectionScope.CurrentUser));
        File.Move(provisorio, Arquivo, overwrite: true);
        chave = nova;
    }

    public static byte[] LerProtegida(string arquivo) =>
        ProtectedData.Unprotect(File.ReadAllBytes(arquivo), Extra, DataProtectionScope.CurrentUser);
}