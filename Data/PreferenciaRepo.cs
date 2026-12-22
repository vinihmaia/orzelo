namespace Orzelo.Data;

// Guarda escolhas simples de cada conta: um nome e um valor
public static class PreferenciaRepo
{
    public static string Ler(long contaId, string chave, string padrao)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Valor FROM Preferencias WHERE ContaId = $conta AND Chave = $chave";
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.Parameters.AddWithValue("$chave", chave);
        return cmd.ExecuteScalar() as string ?? padrao;
    }

    public static void Salvar(long contaId, string chave, string valor)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "INSERT INTO Preferencias (ContaId, Chave, Valor) VALUES ($conta, $chave, $valor) " +
                          "ON CONFLICT(ContaId, Chave) DO UPDATE SET Valor = $valor";
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.Parameters.AddWithValue("$chave", chave);
        cmd.Parameters.AddWithValue("$valor", valor);
        cmd.ExecuteNonQuery();
    }
}