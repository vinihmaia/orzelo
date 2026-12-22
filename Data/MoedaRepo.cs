using Microsoft.Data.Sqlite;

namespace Orzelo.Data;

// Prende cada orçamento à moeda em que foi feito.
// Trocar a moeda em Configurações só vale para os próximos.
public static class MoedaRepo
{
    private static SqliteConnection Abrir()
    {
        var con = Banco.Abrir();
        using var ver = con.CreateCommand();
        ver.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'OrcamentoMoedas'";
        if (Convert.ToInt64(ver.ExecuteScalar()) > 0) return con;

        // Primeira vez: tudo o que já existia foi feito em reais
        using var criar = con.CreateCommand();
        criar.CommandText =
            "CREATE TABLE OrcamentoMoedas (" +
            "OrcamentoId INTEGER PRIMARY KEY REFERENCES Orcamentos(Id) ON DELETE CASCADE, Moeda TEXT NOT NULL); " +
            "INSERT INTO OrcamentoMoedas (OrcamentoId, Moeda) SELECT Id, 'BRL' FROM Orcamentos";
        criar.ExecuteNonQuery();
        return con;
    }

    // Devolve a moeda de cada orçamento. Os que acabaram de ser criados recebem a moeda atual.
    public static Dictionary<long, string> Ler(long contaId, string moedaAtual)
    {
        using var con = Abrir();
        using (var novos = con.CreateCommand())
        {
            novos.CommandText = "INSERT OR IGNORE INTO OrcamentoMoedas (OrcamentoId, Moeda) " +
                                "SELECT Id, $moeda FROM Orcamentos WHERE ContaId = $conta";
            novos.Parameters.AddWithValue("$moeda", moedaAtual);
            novos.Parameters.AddWithValue("$conta", contaId);
            novos.ExecuteNonQuery();
        }

        var moedas = new Dictionary<long, string>();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT m.OrcamentoId, m.Moeda FROM OrcamentoMoedas m " +
                          "JOIN Orcamentos o ON o.Id = m.OrcamentoId WHERE o.ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) moedas[r.GetInt64(0)] = r.GetString(1);
        return moedas;
    }
}