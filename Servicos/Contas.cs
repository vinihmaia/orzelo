using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Orzelo.Data;

namespace Orzelo.Servicos;

// O que aconteceu ao conferir a senha. Espera maior que zero = bloqueado por excesso de erros.
public record Resultado(bool Ok, TimeSpan Espera);

// Uma linha da lista "Últimos acessos"
public record Acesso(DateTime Quando, bool Ok)
{
    public string Texto => Ok ? "Senha correta" : "Senha errada";
    public string QuandoTexto => Quando.Date == DateTime.Today ? $"hoje, {Quando:HH:mm}"
        : Quando.Date == DateTime.Today.AddDays(-1) ? $"ontem, {Quando:HH:mm}" : $"{Quando:dd/MM/yyyy, HH:mm}";
}

// Criar conta, conferir senha, recuperar acesso e excluir.
// A senha nunca é gravada: só o hash (embaralhamento que não dá para desfazer).
public static class Contas
{
    public const int MinimoSenha = 8;
    private const int ErrosPermitidos = 5;

    // Quem está usando o programa agora
    public static long IdAtual { get; private set; }
    public static string UsuarioAtual { get; private set; } = "";

    // Embaralha 600 mil vezes: rápido para quem acerta, lento para quem tenta adivinhar milhões de senhas
    private const int Iteracoes = 600_000;

    // Sem I, O, 0 e 1, que se confundem na hora de anotar
    private const string Letras = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static readonly HashSet<string> Comuns = new(StringComparer.OrdinalIgnoreCase)
    {
        "12345678", "123456789", "1234567890", "87654321", "password", "senha123", "senha1234",
        "qwerty123", "abc12345", "abcd1234", "brasil123", "mudar123", "admin123"
    };

    private record Registro(long Id, string Usuario, byte[] SenhaSal, byte[] SenhaHash, byte[] CodigoSal, byte[] CodigoHash, int Iteracoes);

    // ===================== Regras da senha =====================
    // Devolve o problema, ou null se a senha servir
    public static string? ProblemaSenha(string usuario, string senha)
    {
        if (senha.Length < MinimoSenha) return $"A senha precisa ter pelo menos {MinimoSenha} caracteres.";
        if (Comuns.Contains(senha) || senha.Distinct().Count() < 3) return "Essa senha é muito comum. Escolha outra.";
        if (senha.Equals(usuario, StringComparison.OrdinalIgnoreCase)) return "A senha não pode ser igual ao usuário.";
        return null;
    }

    public static string TextoEspera(TimeSpan espera) => espera.TotalSeconds > 60
        ? $"Muitas senhas erradas. Tente de novo em {Math.Ceiling(espera.TotalMinutes)} minutos."
        : $"Muitas senhas erradas. Tente de novo em {Math.Ceiling(espera.TotalSeconds)} segundos.";

    // ===================== Entrar =====================
    public static bool Existe()
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Contas";
        return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
    }

    public static bool UsuarioExiste(string usuario)
    {
        using var con = Banco.Abrir();
        return Buscar(con, usuario) != null;
    }

    public static Resultado Entrar(string usuario, string senha)
    {
        using var con = Banco.Abrir();
        var conta = Buscar(con, usuario);
        if (conta is null) return new Resultado(false, TimeSpan.Zero);

        var espera = Espera(con, conta.Id);
        if (espera > TimeSpan.Zero) return new Resultado(false, espera);   // bloqueado: nem confere a senha

        bool ok = Bate(senha, conta.SenhaSal, conta.SenhaHash, conta.Iteracoes);
        Registrar(con, conta.Id, ok);
        if (ok) Entrou(conta.Id, conta.Usuario);
        return new Resultado(ok, ok ? TimeSpan.Zero : Espera(con, conta.Id));
    }

    // Pede a senha de novo antes de uma ação importante. Vale o mesmo limite de erros.
    public static Resultado Confirmar(string senha) => Entrar(UsuarioAtual, senha);

    // ===================== Limite de tentativas =====================
    // 5 erros seguidos = 1 minuto de espera. Cada erro a mais dobra o tempo, até 30 minutos.
    // Como fica no banco, fechar e abrir o programa não zera a contagem.
    private static TimeSpan Espera(SqliteConnection con, long contaId)
    {
        int erros = 0;
        DateTime ultimo = DateTime.MinValue;
        foreach (var a in LerAcessos(con, contaId, 50))   // do mais novo para o mais antigo
        {
            if (a.Ok) break;
            if (erros == 0) ultimo = a.Quando;
            erros++;
        }
        if (erros < ErrosPermitidos) return TimeSpan.Zero;

        var castigo = TimeSpan.FromMinutes(Math.Min(30, Math.Pow(2, erros - ErrosPermitidos)));
        var falta = ultimo + castigo - DateTime.Now;
        return falta > castigo ? castigo : falta > TimeSpan.Zero ? falta : TimeSpan.Zero;
    }

    private static void Registrar(SqliteConnection con, long contaId, bool ok)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "INSERT INTO Acessos (ContaId, Quando, Ok) VALUES ($id, $quando, $ok); " +
            // Guarda só os 50 últimos de cada conta
            "DELETE FROM Acessos WHERE ContaId = $id AND Id NOT IN " +
            "(SELECT Id FROM Acessos WHERE ContaId = $id ORDER BY Id DESC LIMIT 50)";
        cmd.Parameters.AddWithValue("$id", contaId);
        cmd.Parameters.AddWithValue("$quando", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$ok", ok ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    private static List<Acesso> LerAcessos(SqliteConnection con, long contaId, int quantos)
    {
        var lista = new List<Acesso>();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Quando, Ok FROM Acessos WHERE ContaId = $id ORDER BY Id DESC LIMIT $quantos";
        cmd.Parameters.AddWithValue("$id", contaId);
        cmd.Parameters.AddWithValue("$quantos", quantos);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            lista.Add(new Acesso(DateTime.ParseExact(r.GetString(0), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), r.GetInt64(1) == 1));
        return lista;
    }

    public static List<Acesso> UltimosAcessos(int quantos)
    {
        using var con = Banco.Abrir();
        return LerAcessos(con, IdAtual, quantos);
    }

    // ===================== Criar e recuperar =====================
    // Cria a conta e devolve o código de recuperação (só aparece uma vez).
    // Se o usuário já existir, devolve null.
    public static string? Criar(string usuario, string senha)
    {
        using var con = Banco.Abrir();
        if (Buscar(con, usuario) != null) return null;

        string codigo = SortearCodigo();
        byte[] senhaSal = NovoSal(), codigoSal = NovoSal();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "INSERT INTO Contas (Usuario, SenhaSal, SenhaHash, CodigoSal, CodigoHash, Iteracoes) " +
            "VALUES ($usuario, $senhaSal, $senhaHash, $codigoSal, $codigoHash, $iteracoes); " +
            "SELECT last_insert_rowid()";   // devolve o Id da conta nova
        cmd.Parameters.AddWithValue("$usuario", usuario);
        cmd.Parameters.AddWithValue("$senhaSal", senhaSal);
        cmd.Parameters.AddWithValue("$senhaHash", Embaralhar(senha, senhaSal, Iteracoes));
        cmd.Parameters.AddWithValue("$codigoSal", codigoSal);
        cmd.Parameters.AddWithValue("$codigoHash", Embaralhar(Limpar(codigo), codigoSal, Iteracoes));
        cmd.Parameters.AddWithValue("$iteracoes", Iteracoes);
        long id = Convert.ToInt64(cmd.ExecuteScalar());
        Registrar(con, id, true);
        Entrou(id, usuario);
        return codigo;
    }

    // Com usuário e código certos, troca a senha e devolve um código novo. Se algo não bater, devolve null.
    public static string? TrocarSenha(string usuario, string codigo, string novaSenha)
    {
        using var con = Banco.Abrir();
        var conta = Buscar(con, usuario);
        if (conta is null || !Bate(Limpar(codigo), conta.CodigoSal, conta.CodigoHash, conta.Iteracoes)) return null;

        string novoCodigo = SortearCodigo();
        GravarSenhaECodigo(con, conta.Id, novaSenha, novoCodigo);
        Registrar(con, conta.Id, true);   // zera a contagem de erros
        Entrou(conta.Id, conta.Usuario);
        return novoCodigo;
    }

    // ===================== Dentro do programa =====================
    // Chame Confirmar(senha) antes destas três.

    // Troca a senha de quem está usando. O código de recuperação também muda,
    // porque ele e a senha são embaralhados juntos. Devolve o código novo.
    public static string TrocarSenhaAtual(string novaSenha)
    {
        using var con = Banco.Abrir();
        string codigo = SortearCodigo();
        GravarSenhaECodigo(con, IdAtual, novaSenha, codigo);
        return codigo;
    }

    public static string GerarCodigo(string senhaAtual) => TrocarSenhaAtual(senhaAtual);   // mesma senha, código novo

    // Apaga tudo o que é da conta atual. As outras contas não mudam.
    public static void ExcluirAtual()
    {
        long id = IdAtual;
        var orcamentos = OrcamentoRepo.Listar(id).Select(o => o.Id).ToList();

        using (var con = Banco.Abrir())
        {
            // Sem isso, o SQLite só marca o espaço como livre, e o conteúdo antigo ainda poderia ser lido
            using (var apagarDeVerdade = con.CreateCommand())
            {
                apagarDeVerdade.CommandText = "PRAGMA secure_delete = ON";
                apagarDeVerdade.ExecuteNonQuery();
            }

            using var tudoOuNada = con.BeginTransaction();
            // A ordem importa: primeiro quem depende dos outros, a conta por último
            foreach (var tabela in new[] { "Orcamentos", "Clientes", "Servicos", "Preferencias", "Empresas", "Acessos" })
            {
                using var cmd = con.CreateCommand();
                cmd.Transaction = tudoOuNada;
                cmd.CommandText = $"DELETE FROM {tabela} WHERE ContaId = $id";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.ExecuteNonQuery();
            }
            using (var conta = con.CreateCommand())
            {
                conta.Transaction = tudoOuNada;
                conta.CommandText = "DELETE FROM Contas WHERE Id = $id";
                conta.Parameters.AddWithValue("$id", id);
                conta.ExecuteNonQuery();
            }
            tudoOuNada.Commit();
        }

        foreach (long orcamento in orcamentos) FotosOrcamento.Excluir(orcamento);
        LogoEmpresa.Remover(id);
        Entrou(0, "");
    }

    // ===================== Peças internas =====================
    private static void Entrou(long id, string usuario)
    {
        IdAtual = id;
        UsuarioAtual = usuario;
    }

    private static Registro? Buscar(SqliteConnection con, string usuario)
    {
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id, Usuario, SenhaSal, SenhaHash, CodigoSal, CodigoHash, Iteracoes FROM Contas WHERE Usuario = $usuario";
        cmd.Parameters.AddWithValue("$usuario", usuario);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new Registro(r.GetInt64(0), r.GetString(1), r.GetFieldValue<byte[]>(2), r.GetFieldValue<byte[]>(3),
            r.GetFieldValue<byte[]>(4), r.GetFieldValue<byte[]>(5), r.GetInt32(6));
    }

    private static void GravarSenhaECodigo(SqliteConnection con, long id, string senha, string codigo)
    {
        byte[] senhaSal = NovoSal(), codigoSal = NovoSal();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "UPDATE Contas SET SenhaSal = $senhaSal, SenhaHash = $senhaHash, " +
            "CodigoSal = $codigoSal, CodigoHash = $codigoHash, Iteracoes = $iteracoes WHERE Id = $id";
        cmd.Parameters.AddWithValue("$senhaSal", senhaSal);
        cmd.Parameters.AddWithValue("$senhaHash", Embaralhar(senha, senhaSal, Iteracoes));
        cmd.Parameters.AddWithValue("$codigoSal", codigoSal);
        cmd.Parameters.AddWithValue("$codigoHash", Embaralhar(Limpar(codigo), codigoSal, Iteracoes));
        cmd.Parameters.AddWithValue("$iteracoes", Iteracoes);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    // "Sal": bytes sorteados que se misturam à senha. Assim, senhas iguais geram hashes diferentes.
    private static byte[] NovoSal() => RandomNumberGenerator.GetBytes(16);

    private static byte[] Embaralhar(string texto, byte[] sal, int iteracoes) =>
        Rfc2898DeriveBytes.Pbkdf2(texto, sal, iteracoes, HashAlgorithmName.SHA256, 32);

    private static bool Bate(string texto, byte[] sal, byte[] hash, int iteracoes) =>
        CryptographicOperations.FixedTimeEquals(Embaralhar(texto, sal, iteracoes), hash);

    // Ex.: K7QF-2MXA-9PRT-HB4W
    private static string SortearCodigo()
    {
        string s = RandomNumberGenerator.GetString(Letras, 16);
        return $"{s[..4]}-{s[4..8]}-{s[8..12]}-{s[12..]}";
    }

    // Aceita o código com ou sem traços, em maiúsculas ou minúsculas
    private static string Limpar(string codigo) =>
        new(codigo.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
}