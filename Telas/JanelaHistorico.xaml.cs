using System.Windows;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

public record LinhaHistorico(string Servicos, string Detalhe, string TotalTexto, string Situacao);

// Tudo o que um cliente já pediu
public partial class JanelaHistorico : Window
{
    public JanelaHistorico(Cliente cliente)
    {
        InitializeComponent();
        Tema.Aplicar(this);
        Nome.Text = cliente.Nome;
        Contato.Text = string.Join(" · ", new[] { cliente.WhatsApp, cliente.Email, cliente.Endereco }.Where(t => t != ""));

        var moedas = MoedaRepo.Ler(Contas.IdAtual, Ajustes.Moeda);
        string MoedaDe(Orcamento o) => moedas.GetValueOrDefault(o.Id, "BRL");
        var orcamentos = OrcamentoRepo.Listar(Contas.IdAtual).Where(o => o.ClienteId == cliente.Id).ToList();
        var aprovados = orcamentos.Where(o => o.Status == "Aprovado").ToList();

        // Os totais somam só reais
        var emReais = aprovados.Where(o => MoedaDe(o) == "BRL").ToList();
        var pagos = RecebimentoRepo.Listar(Contas.IdAtual).ToLookup(r => r.OrcamentoId, r => r.Valor);
        Contratado.Text = Dinheiro.Texto(emReais.Sum(o => o.Total));
        Falta.Text = Dinheiro.Texto(emReais.Sum(o => Math.Max(0, o.Total - pagos[o.Id].Sum())));
        Aprovados.Text = $"{aprovados.Count} de {orcamentos.Count}";

        TituloLista.Text = orcamentos.Count == 0 ? "Nenhum orçamento para este cliente ainda" : "Orçamentos";
        Lista.ItemsSource = orcamentos.Select(o => new LinhaHistorico(
            string.Join(", ", o.Itens.Select(i => i.Nome)), o.Detalhe, Moedas.Texto(o.Total, MoedaDe(o)), o.Situacao)).ToList();
    }
}