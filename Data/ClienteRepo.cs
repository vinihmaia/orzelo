using Microsoft.Data.Sqlite;

namespace Orzelo.Data;

public class Cliente
{
    public long Id { get; set; }
    public string Nome { get; set; } = "";
    public string WhatsApp { get; set; } = "";
    public string Email { get; set; } = "";
    public string Endereco { get; set; } = "";

    // "Padaria Pão Dourado" vira "PP" (aparece no quadradinho da lista)
    public string Iniciais => string.Concat(Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(p => char.ToUpper(p[0])));
}

public static class ClienteRepo
{
    public static List<Cliente> Listar(long contaId)
    {
        var lista = new List<Cliente>();
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, WhatsApp, Email, Endereco FROM Clientes WHERE ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            lista.Add(new Cliente
            {
                Id = r.GetInt64(0), Nome = r.GetString(1), WhatsApp = r.GetString(2),
                Email = r.GetString(3), Endereco = r.GetString(4)
            });
        }
        // Ordena aqui, e não no banco, para "Ótica" ficar junto do O
        return lista.OrderBy(c => c.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Id zero = cliente novo; senão, atualiza o que já existe
    public static void Salvar(long contaId, Cliente c)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = c.Id == 0
            ? "INSERT INTO Clientes (ContaId, Nome, WhatsApp, Email, Endereco) VALUES ($conta, $nome, $whats, $email, $endereco)"
            : "UPDATE Clientes SET Nome = $nome, WhatsApp = $whats, Email = $email, Endereco = $endereco " +
              "WHERE Id = $id AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.Parameters.AddWithValue("$id", c.Id);
        cmd.Parameters.AddWithValue("$nome", c.Nome);
        cmd.Parameters.AddWithValue("$whats", c.WhatsApp);
        cmd.Parameters.AddWithValue("$email", c.Email);
        cmd.Parameters.AddWithValue("$endereco", c.Endereco);
        cmd.ExecuteNonQuery();
    }

    // Devolve false se o cliente já tiver orçamento: o próprio banco bloqueia
    public static bool Excluir(long contaId, long id)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Clientes WHERE Id = $id AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$conta", contaId);
        try
        {
            cmd.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) { return false; }   // 19 = está em uso
    }
}