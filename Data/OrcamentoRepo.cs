using System.Globalization;
using Microsoft.Data.Sqlite;
using Orzelo.Servicos;

namespace Orzelo.Data;

public class ItemOrcamento
{
    public string Nome { get; set; } = "";
    public string Unidade { get; set; } = "serviço";
    public decimal Quantidade { get; set; } = 1;
    public decimal Preco { get; set; }
    public decimal Custo { get; set; }
    public decimal Total => Math.Round(Quantidade * Preco, 2, MidpointRounding.AwayFromZero);
}

public class Orcamento
{
    public long Id { get; set; }          // zero = ainda não foi salvo
    public int Numero { get; set; }
    public long ClienteId { get; set; }
    public string ClienteNome { get; set; } = "";
    public string Status { get; set; } = "Rascunho";   // Rascunho, Enviado, Aprovado ou Recusado
    public DateTime Criado { get; set; } = DateTime.Today;
    public int ValidadeDias { get; set; } = 15;
    public DateTime ValidoAte { get; set; } = DateTime.Today.AddDays(15);
    public DateTime? EnviadoEm { get; set; }
    public DateTime? RespondidoEm { get; set; }
    public string DescontoTipo { get; set; } = "%";    // "%" ou "R$"
    public decimal Desconto { get; set; }
    public string Pagamento { get; set; } = "";
    public List<ItemOrcamento> Itens { get; set; } = new();

    // ----- Contas -----
    public decimal Subtotal => Itens.Sum(i => i.Total);
    public decimal ValorDesconto => Math.Min(Subtotal, DescontoTipo == "%"
        ? Math.Round(Subtotal * Math.Min(100, Desconto) / 100, 2, MidpointRounding.AwayFromZero)
        : Desconto);   // nunca maior que o total
    public decimal Total => Subtotal - ValorDesconto;
    public decimal Lucro => Total - Itens.Sum(i => Math.Round(i.Quantidade * i.Custo, 2, MidpointRounding.AwayFromZero));

    // "Vencido" não é gravado: é um enviado que passou da validade
    public string Situacao => Status == "Enviado" && ValidoAte < DateTime.Today ? "Vencido" : Status;

    // ----- Textos prontos para as listas -----
    public string NumeroTexto => Numero.ToString("0000");
    public string TotalTexto => Dinheiro.Texto(Total);
    public string Detalhe => Situacao switch
    {
        "Vencido" => $"{NumeroTexto} · venceu em {ValidoAte:dd/MM/yyyy}",
        "Aprovado" => $"{NumeroTexto} · aprovado em {RespondidoEm:dd/MM/yyyy}",
        "Recusado" => $"{NumeroTexto} · recusado em {RespondidoEm:dd/MM/yyyy}",
        _ => $"{NumeroTexto} · válido até {ValidoAte:dd/MM/yyyy}"
    };
}

// As condições que já vêm preenchidas em todo orçamento novo
public static class Condicoes
{
    public static int Validade(long contaId) =>
        int.TryParse(PreferenciaRepo.Ler(contaId, "ValidadePadrao", "15"), out int dias) ? dias : 15;

    public static string Pagamento(long contaId) =>
        PreferenciaRepo.Ler(contaId, "PagamentoPadrao", "50% na aprovação e 50% na entrega");

    public static void Salvar(long contaId, int validade, string pagamento)
    {
        PreferenciaRepo.Salvar(contaId, "ValidadePadrao", validade.ToString());
        PreferenciaRepo.Salvar(contaId, "PagamentoPadrao", pagamento);
    }
}

public static class OrcamentoRepo
{
    // Do mais novo para o mais antigo, já com os itens
    public static List<Orcamento> Listar(long contaId)
    {
        var lista = new List<Orcamento>();
        using var con = Banco.Abrir();
        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                "SELECT o.Id, o.Numero, o.ClienteId, c.Nome, o.Status, o.Criado, o.ValidadeDias, o.ValidoAte, " +
                "o.EnviadoEm, o.RespondidoEm, o.DescontoTipo, o.Desconto, o.Pagamento " +
                "FROM Orcamentos o JOIN Clientes c ON c.Id = o.ClienteId WHERE o.ContaId = $conta ORDER BY o.Numero DESC";
            cmd.Parameters.AddWithValue("$conta", contaId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                lista.Add(new Orcamento
                {
                    Id = r.GetInt64(0), Numero = r.GetInt32(1), ClienteId = r.GetInt64(2), ClienteNome = r.GetString(3),
                    Status = r.GetString(4), Criado = Data(r.GetString(5)), ValidadeDias = r.GetInt32(6), ValidoAte = Data(r.GetString(7)),
                    EnviadoEm = r.IsDBNull(8) ? null : Data(r.GetString(8)),
                    RespondidoEm = r.IsDBNull(9) ? null : Data(r.GetString(9)),
                    DescontoTipo = r.GetString(10), Desconto = Dinheiro.Reais(r.GetInt64(11)), Pagamento = r.GetString(12)
                });
            }
        }

        var porId = lista.ToDictionary(o => o.Id);
        using var itens = con.CreateCommand();
        itens.CommandText =
            "SELECT i.OrcamentoId, i.Nome, i.Unidade, i.Quantidade, i.Preco, i.Custo FROM OrcamentoItens i " +
            "JOIN Orcamentos o ON o.Id = i.OrcamentoId WHERE o.ContaId = $conta ORDER BY i.Id";
        itens.Parameters.AddWithValue("$conta", contaId);
        using var ri = itens.ExecuteReader();
        while (ri.Read())
        {
            porId[ri.GetInt64(0)].Itens.Add(new ItemOrcamento
            {
                Nome = ri.GetString(1), Unidade = ri.GetString(2), Quantidade = Dinheiro.Reais(ri.GetInt64(3)),
                Preco = Dinheiro.Reais(ri.GetInt64(4)), Custo = Dinheiro.Reais(ri.GetInt64(5))
            });
        }
        return lista;
    }

    // Grava o orçamento e os itens de uma vez. Se algo falhar no meio, nada é gravado (isso é uma "transação").
    public static void Salvar(long contaId, Orcamento o)
    {
        using var con = Banco.Abrir();
        using var tudoOuNada = con.BeginTransaction();

        bool novo = o.Id == 0;
        if (novo)
        {
            using var proximo = con.CreateCommand();
            proximo.Transaction = tudoOuNada;
            proximo.CommandText = "SELECT COALESCE(MAX(Numero), 0) + 1 FROM Orcamentos WHERE ContaId = $conta";
            proximo.Parameters.AddWithValue("$conta", contaId);
            o.Numero = Convert.ToInt32(proximo.ExecuteScalar());
        }

        using (var cmd = con.CreateCommand())
        {
            cmd.Transaction = tudoOuNada;
            cmd.CommandText = novo
                ? "INSERT INTO Orcamentos (ContaId, Numero, ClienteId, Status, Criado, ValidadeDias, ValidoAte, EnviadoEm, " +
                  "RespondidoEm, DescontoTipo, Desconto, Pagamento) VALUES ($conta, $numero, $cliente, $status, $criado, $dias, " +
                  "$ate, $enviado, $respondido, $tipo, $desconto, $pagamento); SELECT last_insert_rowid()"
                : "UPDATE Orcamentos SET ClienteId = $cliente, Status = $status, ValidadeDias = $dias, ValidoAte = $ate, " +
                  "EnviadoEm = $enviado, RespondidoEm = $respondido, DescontoTipo = $tipo, Desconto = $desconto, " +
                  "Pagamento = $pagamento WHERE Id = $id AND ContaId = $conta";
            cmd.Parameters.AddWithValue("$id", o.Id);
            cmd.Parameters.AddWithValue("$conta", contaId);
            cmd.Parameters.AddWithValue("$numero", o.Numero);
            cmd.Parameters.AddWithValue("$cliente", o.ClienteId);
            cmd.Parameters.AddWithValue("$status", o.Status);
            cmd.Parameters.AddWithValue("$criado", Texto(o.Criado));
            cmd.Parameters.AddWithValue("$dias", o.ValidadeDias);
            cmd.Parameters.AddWithValue("$ate", Texto(o.ValidoAte));
            cmd.Parameters.AddWithValue("$enviado", o.EnviadoEm is { } e ? Texto(e) : DBNull.Value);
            cmd.Parameters.AddWithValue("$respondido", o.RespondidoEm is { } r ? Texto(r) : DBNull.Value);
            cmd.Parameters.AddWithValue("$tipo", o.DescontoTipo);
            cmd.Parameters.AddWithValue("$desconto", Dinheiro.Centavos(o.Desconto));
            cmd.Parameters.AddWithValue("$pagamento", o.Pagamento);
            if (novo) o.Id = Convert.ToInt64(cmd.ExecuteScalar());
            else cmd.ExecuteNonQuery();
        }

        // Mais simples e seguro que comparar item por item: apaga os antigos e grava os atuais
        using (var limpar = con.CreateCommand())
        {
            limpar.Transaction = tudoOuNada;
            limpar.CommandText = "DELETE FROM OrcamentoItens WHERE OrcamentoId = $id";
            limpar.Parameters.AddWithValue("$id", o.Id);
            limpar.ExecuteNonQuery();
        }
        foreach (var i in o.Itens)
        {
            using var cmd = con.CreateCommand();
            cmd.Transaction = tudoOuNada;
            cmd.CommandText = "INSERT INTO OrcamentoItens (OrcamentoId, Nome, Unidade, Quantidade, Preco, Custo) " +
                              "VALUES ($id, $nome, $unidade, $quantidade, $preco, $custo)";
            cmd.Parameters.AddWithValue("$id", o.Id);
            cmd.Parameters.AddWithValue("$nome", i.Nome);
            cmd.Parameters.AddWithValue("$unidade", i.Unidade);
            cmd.Parameters.AddWithValue("$quantidade", Dinheiro.Centavos(i.Quantidade));   // 1,5 vira 150
            cmd.Parameters.AddWithValue("$preco", Dinheiro.Centavos(i.Preco));
            cmd.Parameters.AddWithValue("$custo", Dinheiro.Centavos(i.Custo));
            cmd.ExecuteNonQuery();
        }
        tudoOuNada.Commit();
    }

    // Os itens saem junto (ON DELETE CASCADE)
    public static void Excluir(long contaId, long id)
    {
        using var con = Banco.Abrir();
        using var cmd = con.CreateCommand();
        cmd.CommandText = "DELETE FROM Orcamentos WHERE Id = $id AND ContaId = $conta";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$conta", contaId);
        cmd.ExecuteNonQuery();
    }

    private static string Texto(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime Data(string s) => DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}