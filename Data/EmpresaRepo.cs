namespace Orzelo.Data;

// Os dados do comércio
public class Empresa
{
    public string Nome { get; set; } = "";
    public string Email { get; set; } = "";
    public string WhatsApp { get; set; } = "";
    public string Ramo { get; set; } = "";
    public string Cidade { get; set; } = "";
    public string Documento { get; set; } = "";   // CNPJ ou CPF, opcional
}

public static class EmpresaRepo
{
    // Se a pessoa ainda não preencheu, devolve uma empresa em branco
    public static Empresa Ler(long contaId)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Nome, Email, WhatsApp, Ramo, Cidade, Documento FROM Empresas WHERE ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return new Empresa();
        return new Empresa
        {
            Nome = r.GetString(0), Email = r.GetString(1), WhatsApp = r.GetString(2),
            Ramo = r.GetString(3), Cidade = r.GetString(4), Documento = r.GetString(5)
        };
    }

    // Cria na primeira vez e atualiza nas próximas
    public static void Salvar(long contaId, Empresa e)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText =
            "INSERT INTO Empresas (ContaId, Nome, Email, WhatsApp, Ramo, Cidade, Documento) " +
            "VALUES ($conta, $nome, $email, $whats, $ramo, $cidade, $documento) " +
            "ON CONFLICT(ContaId) DO UPDATE SET Nome = $nome, Email = $email, WhatsApp = $whats, " +
            "Ramo = $ramo, Cidade = $cidade, Documento = $documento";
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.Parameters.AddWithValue("$nome", e.Nome);
        cmd.Parameters.AddWithValue("$email", e.Email);
        cmd.Parameters.AddWithValue("$whats", e.WhatsApp);
        cmd.Parameters.AddWithValue("$ramo", e.Ramo);
        cmd.Parameters.AddWithValue("$cidade", e.Cidade);
        cmd.Parameters.AddWithValue("$documento", e.Documento);
        cmd.ExecuteNonQuery();
    }
}