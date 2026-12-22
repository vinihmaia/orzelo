using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Orzelo.Data;

// O dia e a hora de um serviço aprovado
public class Compromisso
{
    public long OrcamentoId { get; set; }
    public DateTime Inicio { get; set; }
    public bool Concluido { get; set; }
}

public static class AgendaRepo
{
    private const string Formato = "yyyy-MM-dd HH:mm";

    private static SqliteConnection Abrir()
    {
        var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE IF NOT EXISTS Agenda (" +
            "OrcamentoId INTEGER PRIMARY KEY REFERENCES Orcamentos(Id) ON DELETE CASCADE, " +
            "Inicio TEXT NOT NULL, Concluido INTEGER NOT NULL)";
        cmd.ExecuteNonQuery();
        return con;
    }

    public static Dictionary<long, Compromisso> Listar(long contaId)
    {
        var lista = new Dictionary<long, Compromisso>();
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT a.OrcamentoId, a.Inicio, a.Concluido FROM Agenda a " +
                          "JOIN Orcamentos o ON o.Id = a.OrcamentoId WHERE o.ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            lista[r.GetInt64(0)] = new Compromisso
            {
                OrcamentoId = r.GetInt64(0),
                Inicio = DateTime.ParseExact(r.GetString(1), Formato, CultureInfo.InvariantCulture),
                Concluido = r.GetInt64(2) == 1
            };
        }
        return lista;
    }

    // Cria ou atualiza: cada orçamento tem um horário só
    public static void Salvar(long contaId, Compromisso c)
    {
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "INSERT INTO Agenda (OrcamentoId, Inicio, Concluido) " +
                          "SELECT Id, $inicio, $concluido FROM Orcamentos WHERE Id = $orcamento AND ContaId = $conta " +
                          "ON CONFLICT(OrcamentoId) DO UPDATE SET Inicio = $inicio, Concluido = $concluido";
        cmd.Parameters.AddWithValue("$inicio", c.Inicio.ToString(Formato, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$concluido", c.Concluido ? 1 : 0);
        cmd.Parameters.AddWithValue("$orcamento", c.OrcamentoId);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }

    public static void Remover(long contaId, long orcamentoId)
    {
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Agenda WHERE OrcamentoId = $orcamento " +
                          "AND OrcamentoId IN (SELECT Id FROM Orcamentos WHERE ContaId = $conta)";
        cmd.Parameters.AddWithValue("$orcamento", orcamentoId);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }
}