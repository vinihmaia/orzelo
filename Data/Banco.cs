using System.IO;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Orzelo.Data;

// Abre o banco criptografado e cria as tabelas
public static class Banco
{
    // C:\Users\SEU_USUARIO\AppData\Local\Orzelo
    public static readonly string Pasta = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Orzelo");

    public static readonly string Arquivo = Path.Combine(Pasta, "orzelo.db");
    private static readonly string Antigo = Path.Combine(Pasta, "orzelo-antes-da-criptografia.db");

    public static SqliteConnection Abrir() => Conectar(Arquivo, Cofre.Senha, manterAberta: true);

    private static SqliteConnection Conectar(string arquivo, string? senha, bool manterAberta = false)
    {
        var texto = new SqliteConnectionStringBuilder { DataSource = arquivo, ForeignKeys = true, Pooling = manterAberta };
        if (senha != null) texto.Password = senha;
        var con = new SqliteConnection(texto.ToString());
        try
        {
            con.Open();
            return con;
        }
        catch
        {
            con.Dispose();
            throw;
        }
    }

    // ===================== Ao abrir o programa =====================
    public static void Preparar()
    {
        Directory.CreateDirectory(Pasta);
        bool existe = File.Exists(Arquivo) && new FileInfo(Arquivo).Length > 0;
        bool semCriptografia = existe && EstaSemCriptografia(Arquivo);

        if (Cofre.Existe)
        {
            try { Cofre.Carregar(); }
            catch (CryptographicException)
            {
                if (existe && !semCriptografia) throw new BancoTrancado();
                Cofre.CriarNova();   // não há nada trancado com a chave antiga
            }
        }
        else if (existe && !semCriptografia) throw new BancoTrancado();
        else Cofre.CriarNova();

        if (semCriptografia) Criptografar();

        try { CriarTabelas(); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 26) { throw new BancoTrancado(); }   // 26 = a chave não abre

        // Na segunda vez que o banco criptografado abre bem, a cópia antiga (sem proteção) é apagada
        if (!semCriptografia && File.Exists(Antigo)) File.Delete(Antigo);
    }

    // Todo banco comum do SQLite começa com este texto. Criptografado, vira um monte de bytes sem sentido.
    private static bool EstaSemCriptografia(string arquivo)
    {
        var inicio = new byte[16];
        using var f = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return f.Read(inicio, 0, 16) == 16 && inicio.AsSpan().SequenceEqual("SQLite format 3\0"u8);
    }

    // Trabalha numa cópia e só troca depois de conferir. Se algo falhar, o banco original fica como estava.
    private static void Criptografar()
    {
        string copia = Arquivo + ".tmp";
        SqliteConnection.ClearAllPools();
        using (var con = Conectar(Arquivo, senha: null)) Executar(con, "PRAGMA journal_mode = DELETE");
        File.Copy(Arquivo, copia, overwrite: true);

        long linhas;
        using (var con = Conectar(copia, senha: null))
        {
            linhas = ContarLinhas(con);
            Executar(con, $"PRAGMA rekey = '{Cofre.Senha}'");   // é este comando que criptografa
        }

        bool certo = !EstaSemCriptografia(copia);
        if (certo)
        {
            using var con = Conectar(copia, Cofre.Senha);
            using var cmd = con.CreateCommand();
            cmd.CommandText = "PRAGMA integrity_check";
            certo = (string?)cmd.ExecuteScalar() == "ok" && ContarLinhas(con) == linhas;
        }
        if (!certo)
        {
            File.Delete(copia);
            throw new InvalidOperationException("Não consegui criptografar o banco. Seus dados não foram alterados.");
        }

        File.Move(Arquivo, Antigo, overwrite: true);
        File.Move(copia, Arquivo);
    }

    // Soma as linhas de todas as tabelas, para conferir que nada se perdeu
    private static long ContarLinhas(SqliteConnection con)
    {
        var tabelas = new List<string>();
        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
            using var r = cmd.ExecuteReader();
            while (r.Read()) tabelas.Add(r.GetString(0));
        }
        long total = 0;
        foreach (var tabela in tabelas)
        {
            using var cmd = con.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM \"{tabela}\"";
            total += Convert.ToInt64(cmd.ExecuteScalar());
        }
        return total;
    }

    private static void Executar(SqliteConnection con, string sql)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    // Banco que não abre: guarda de lado, sem apagar, e deixa o programa começar vazio
    public static void GuardarTrancado()
    {
        SqliteConnection.ClearAllPools();
        string quando = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (File.Exists(Arquivo)) File.Move(Arquivo, Path.Combine(Pasta, $"orzelo-trancado-{quando}.db"));
        if (Cofre.Existe) File.Move(Cofre.Arquivo, Path.Combine(Pasta, $"chave-trancada-{quando}.bin"));
    }

    // ===================== Usados pelo backup =====================
    public static byte[] LerArquivo()
    {
        SqliteConnection.ClearAllPools();   // solta o arquivo para poder copiar
        return File.ReadAllBytes(Arquivo);
    }

    // Confere se o banco do backup abre com a chave dele, antes de trocar qualquer coisa
    public static void Conferir(byte[] banco, byte[] chave)
    {
        string teste = Path.Combine(Pasta, "conferir.tmp");
        try
        {
            File.WriteAllBytes(teste, banco);
            using var con = Conectar(teste, Cofre.Formatar(chave));
            using var cmd = con.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Contas', 'Clientes', 'Orcamentos')";
            if (Convert.ToInt64(cmd.ExecuteScalar()) != 3) throw new FormatException("Esse arquivo não é um backup do Orzelo.");
        }
        finally { File.Delete(teste); }
    }

    public static void Trocar(byte[] banco, byte[] chave)
    {
        SqliteConnection.ClearAllPools();
        string novo = Arquivo + ".tmp";
        File.WriteAllBytes(novo, banco);
        Cofre.Adotar(chave);
        File.Move(novo, Arquivo, overwrite: true);
        CriarTabelas();   // cria tabelas que um backup antigo talvez não tenha
    }

    // ===================== Tabelas =====================
    public static void CriarTabelas()
    {
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE IF NOT EXISTS Contas (" +
            "Id INTEGER PRIMARY KEY, " +
            "Usuario TEXT NOT NULL UNIQUE COLLATE NOCASE, " +   // NOCASE: "Vinicius" = "vinicius"
            "SenhaSal BLOB NOT NULL, SenhaHash BLOB NOT NULL, " +
            "CodigoSal BLOB NOT NULL, CodigoHash BLOB NOT NULL, " +
            "Iteracoes INTEGER NOT NULL); " +

            // Cada vez que alguém digita a senha: certa ou errada
            "CREATE TABLE IF NOT EXISTS Acessos (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "ContaId INTEGER NOT NULL REFERENCES Contas(Id), " +
            "Quando TEXT NOT NULL, Ok INTEGER NOT NULL); " +

            // Uma empresa por conta: são os dados que aparecem no PDF
            "CREATE TABLE IF NOT EXISTS Empresas (" +
            "ContaId INTEGER PRIMARY KEY REFERENCES Contas(Id), " +
            "Nome TEXT NOT NULL, Email TEXT NOT NULL, WhatsApp TEXT NOT NULL, " +
            "Ramo TEXT NOT NULL, Cidade TEXT NOT NULL, Documento TEXT NOT NULL); " +

            // Escolhas de cada conta: tema, validade padrão, tempo para bloquear...
            "CREATE TABLE IF NOT EXISTS Preferencias (" +
            "ContaId INTEGER NOT NULL REFERENCES Contas(Id), " +
            "Chave TEXT NOT NULL, Valor TEXT NOT NULL, PRIMARY KEY (ContaId, Chave)); " +

            "CREATE TABLE IF NOT EXISTS Clientes (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "ContaId INTEGER NOT NULL REFERENCES Contas(Id), " +
            "Nome TEXT NOT NULL, WhatsApp TEXT NOT NULL, Email TEXT NOT NULL, Endereco TEXT NOT NULL); " +

            // Preço e custo em centavos: número inteiro não perde centavo em conta nenhuma
            "CREATE TABLE IF NOT EXISTS Servicos (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "ContaId INTEGER NOT NULL REFERENCES Contas(Id), " +
            "Nome TEXT NOT NULL, Unidade TEXT NOT NULL, Preco INTEGER NOT NULL, Custo INTEGER NOT NULL); " +

            "CREATE TABLE IF NOT EXISTS Orcamentos (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "ContaId INTEGER NOT NULL REFERENCES Contas(Id), Numero INTEGER NOT NULL, " +
            "ClienteId INTEGER NOT NULL REFERENCES Clientes(Id), Status TEXT NOT NULL, " +
            "Criado TEXT NOT NULL, ValidadeDias INTEGER NOT NULL, ValidoAte TEXT NOT NULL, " +
            "EnviadoEm TEXT, RespondidoEm TEXT, " +
            "DescontoTipo TEXT NOT NULL, Desconto INTEGER NOT NULL, Pagamento TEXT NOT NULL, " +
            "UNIQUE (ContaId, Numero)); " +

            // Os itens guardam nome, preço e custo do dia: é a "foto" que não muda depois
            "CREATE TABLE IF NOT EXISTS OrcamentoItens (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "OrcamentoId INTEGER NOT NULL REFERENCES Orcamentos(Id) ON DELETE CASCADE, " +
            "Nome TEXT NOT NULL, Unidade TEXT NOT NULL, " +
            "Quantidade INTEGER NOT NULL, Preco INTEGER NOT NULL, Custo INTEGER NOT NULL)";
        cmd.ExecuteNonQuery();
    }
}