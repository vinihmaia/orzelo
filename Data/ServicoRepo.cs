using Orzelo.Servicos;

namespace Orzelo.Data;

public class Servico
{
    public long Id { get; set; }
    public string Nome { get; set; } = "";
    public string Unidade { get; set; } = "serviço";
    public decimal Preco { get; set; }
    public decimal Custo { get; set; }   // opcional: zero = não informado

    // Textos prontos para a lista
    public string PrecoTexto => Dinheiro.Texto(Preco);
    public string Detalhe => Custo > 0 ? $"por {Unidade} · lucro {Dinheiro.Texto(Preco - Custo)}" : $"por {Unidade}";
}

public static class ServicoRepo
{
    public static List<Servico> Listar(long contaId)
    {
        var lista = new List<Servico>();
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "SELECT Id, Nome, Unidade, Preco, Custo FROM Servicos WHERE ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            lista.Add(new Servico
            {
                Id = r.GetInt64(0), Nome = r.GetString(1), Unidade = r.GetString(2),
                Preco = Dinheiro.Reais(r.GetInt64(3)), Custo = Dinheiro.Reais(r.GetInt64(4))
            });
        }
        return lista.OrderBy(s => s.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static void Salvar(long contaId, Servico s)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = s.Id == 0
            ? "INSERT INTO Servicos (ContaId, Nome, Unidade, Preco, Custo) VALUES ($conta, $nome, $unidade, $preco, $custo)"
            : "UPDATE Servicos SET Nome = $nome, Unidade = $unidade, Preco = $preco, Custo = $custo " +
              "WHERE Id = $id AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.Parameters.AddWithValue("$id", s.Id);
        cmd.Parameters.AddWithValue("$nome", s.Nome);
        cmd.Parameters.AddWithValue("$unidade", s.Unidade);
        cmd.Parameters.AddWithValue("$preco", Dinheiro.Centavos(s.Preco));
        cmd.Parameters.AddWithValue("$custo", Dinheiro.Centavos(s.Custo));
        cmd.ExecuteNonQuery();
    }

    public static void Excluir(long contaId, long id)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Servicos WHERE Id = $id AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }
}