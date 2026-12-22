using System.Globalization;
using Microsoft.Data.Sqlite;
using Orzelo.Servicos;

namespace Orzelo.Data;

// Um pagamento que o cliente fez
public class Recebimento
{
    public long Id { get; set; }
    public long OrcamentoId { get; set; }
    public DateTime Quando { get; set; } = DateTime.Today;
    public decimal Valor { get; set; }
    public string Forma { get; set; } = "Pix";
    public string Detalhe => $"{Quando:dd/MM/yyyy} · {Forma}";
}

public static class RecebimentoRepo
{
    private static SqliteConnection Abrir()
    {
        var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE IF NOT EXISTS Recebimentos (" +
            "Id INTEGER PRIMARY KEY AUTOINCREMENT, " +
            "OrcamentoId INTEGER NOT NULL REFERENCES Orcamentos(Id) ON DELETE CASCADE, " +
            "Quando TEXT NOT NULL, Valor INTEGER NOT NULL, Forma TEXT NOT NULL)";
        cmd.ExecuteNonQuery();
        return con;
    }

    // Do mais novo para o mais antigo
    public static List<Recebimento> Listar(long contaId)
    {
        var lista = new List<Recebimento>();
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT r.Id, r.OrcamentoId, r.Quando, r.Valor, r.Forma FROM Recebimentos r " +
                          "JOIN Orcamentos o ON o.Id = r.OrcamentoId WHERE o.ContaId = $conta ORDER BY r.Quando DESC, r.Id DESC";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            lista.Add(new Recebimento
            {
                Id = r.GetInt64(0), OrcamentoId = r.GetInt64(1),
                Quando = DateTime.ParseExact(r.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Valor = Dinheiro.Reais(r.GetInt64(3)), Forma = r.GetString(4)
            });
        }
        return lista;
    }

    public static void Inserir(long contaId, Recebimento novo)
    {
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        // Só grava se o orçamento for mesmo desta conta
        cmd.CommandText = "INSERT INTO Recebimentos (OrcamentoId, Quando, Valor, Forma) " +
                          "SELECT Id, $quando, $valor, $forma FROM Orcamentos WHERE Id = $orcamento AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$quando", novo.Quando.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$valor", Dinheiro.Centavos(novo.Valor));
        cmd.Parameters.AddWithValue("$forma", novo.Forma);
        cmd.Parameters.AddWithValue("$orcamento", novo.OrcamentoId);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }

    public static void Excluir(long contaId, long id)
    {
        using var con = Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Recebimentos WHERE Id = $id AND OrcamentoId IN (SELECT Id FROM Orcamentos WHERE ContaId = $conta)";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }
}