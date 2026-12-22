using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Um item da lista "Primeiros passos"
public record Passo(string Marca, string Titulo, string Detalhe, string Tela);

// Um item da lista "Últimos orçamentos"
public record Ultimo(Orcamento Orcamento, string ClienteNome, string Detalhe, string Situacao, string TotalTexto);

public partial class TelaPainel : UserControl
{
    private readonly Action<string> irPara;                // troca de tela
    private readonly Action<Orcamento?> abrirOrcamento;    // null = novo
    private readonly bool esconder = Ajustes.EsconderValores;

    public TelaPainel(Action<string> irPara, Action<Orcamento?> abrirOrcamento)
    {
        InitializeComponent();
        this.irPara = irPara;
        this.abrirOrcamento = abrirOrcamento;

        var empresa = EmpresaRepo.Ler(Contas.IdAtual);
        var orcamentos = OrcamentoRepo.Listar(Contas.IdAtual);
        var moedas = MoedaRepo.Ler(Contas.IdAtual, Ajustes.Moeda);
        string MoedaDe(Orcamento o) => moedas.GetValueOrDefault(o.Id, "BRL");

        Saudacao.Text = $"Olá, {Contas.UsuarioAtual}!";
        Comercio.Text = empresa.Nome == "" ? "Preencha os dados do seu comércio para começar." : ResumoAgenda(orcamentos) ?? empresa.Nome;

        MostrarNumeros(orcamentos, MoedaDe);
        MostrarPassos(empresa, orcamentos.Count);
        Ultimos.ItemsSource = orcamentos.Take(4)
            .Select(o => new Ultimo(o, o.ClienteNome, o.Detalhe, o.Situacao, Valor(o.Total, MoedaDe(o)))).ToList();
        CartaoUltimos.Visibility = orcamentos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private string Valor(decimal v, string moeda = "BRL") => esconder ? "••••••" : Moedas.Texto(v, moeda);

    // "Próximo serviço: Amanhã, 09:00, Padaria Pão Dourado". Null se não houver nada para avisar.
    private static string? ResumoAgenda(List<Orcamento> orcamentos)
    {
        var agenda = AgendaRepo.Listar(Contas.IdAtual);
        var itens = orcamentos.Where(o => o.Status == "Aprovado").Select(o => new ItemAgenda(o, agenda.GetValueOrDefault(o.Id))).ToList();
        var avisos = new List<string>();

        var proximo = itens.Where(i => !i.Concluido && i.Compromisso?.Inicio >= DateTime.Now).MinBy(i => i.Compromisso!.Inicio);
        if (proximo != null) avisos.Add($"Próximo serviço: {proximo.Dia}, {proximo.Hora}, {proximo.ClienteNome}");
        int semData = itens.Count(i => i.Compromisso is null);
        if (semData > 0) avisos.Add($"{semData} aprovado(s) sem data na agenda");
        return avisos.Count > 0 ? string.Join(" · ", avisos) : null;
    }

    private void MostrarNumeros(List<Orcamento> todos, Func<Orcamento, string> moedaDe)
    {
        // Esperando resposta e ainda dentro da validade
        var abertos = todos.Where(o => o.Situacao == "Enviado").ToList();
        int vencidos = todos.Count(o => o.Situacao == "Vencido");
        AbertoValor.Text = SomarReais(abertos, moedaDe);
        AbertoTexto.Text = Propostas(abertos, moedaDe) + (vencidos > 0 ? $" · {vencidos} vencida(s)" : "");

        var hoje = DateTime.Today;
        var aprovados = todos.Where(o => o.Status == "Aprovado").ToList();
        var doMes = aprovados.Where(o => o.RespondidoEm is { } d && d.Year == hoje.Year && d.Month == hoje.Month).ToList();
        var pagos = RecebimentoRepo.Listar(Contas.IdAtual).ToLookup(r => r.OrcamentoId, r => r.Valor);
        decimal falta = aprovados.Where(o => moedaDe(o) == "BRL").Sum(o => Math.Max(0, o.Total - pagos[o.Id].Sum()));
        AprovadoValor.Text = SomarReais(doMes, moedaDe);
        AprovadoTexto.Text = Propostas(doMes, moedaDe) + (falta > 0 ? $" · a receber {Valor(falta)}" : "");

        // De todas as que tiveram resposta, quantas foram aprovadas
        int respondidos = aprovados.Count + todos.Count(o => o.Status == "Recusado");
        TaxaValor.Text = respondidos == 0 ? "—" : $"{(decimal)aprovados.Count / respondidos:P0}";
        TaxaTexto.Text = respondidos == 0 ? "nenhuma respondida" : $"{aprovados.Count} de {respondidos} respondidas";
    }

    private string SomarReais(List<Orcamento> lista, Func<Orcamento, string> moedaDe) =>
        Valor(lista.Where(o => moedaDe(o) == "BRL").Sum(o => o.Total));

    private static string Propostas(List<Orcamento> lista, Func<Orcamento, string> moedaDe)
    {
        int outras = lista.Count(o => moedaDe(o) != "BRL");
        string texto = lista.Count == 1 ? "1 proposta" : $"{lista.Count} propostas";
        return outras > 0 ? $"{texto}, {outras} em outra moeda (fora da soma)" : texto;
    }

    private void MostrarPassos(Empresa empresa, int orcamentos)
    {
        bool completa = empresa.Nome != "" && empresa.WhatsApp != "";
        int clientes = ClienteRepo.Listar(Contas.IdAtual).Count;
        int servicos = ServicoRepo.Listar(Contas.IdAtual).Count;

        Passos.ItemsSource = new[]
        {
            new Passo(completa ? "✓" : "1", "Dados do comércio",
                completa ? "Prontos para aparecer no PDF." : "Nome, WhatsApp e logo que aparecem no PDF.", "Minha empresa"),
            new Passo(clientes > 0 ? "✓" : "2", "Cadastre um cliente",
                clientes > 0 ? $"Cadastrados: {clientes}" : "Para quem você vai enviar a proposta.", "Clientes"),
            new Passo(servicos > 0 ? "✓" : "3", "Cadastre seus serviços",
                servicos > 0 ? $"Cadastrados: {servicos}" : "O preço já vai pronto para o orçamento.", "Serviços"),
            new Passo(orcamentos > 0 ? "✓" : "4", "Faça o primeiro orçamento",
                "Escolha o cliente, os serviços e gere o PDF.", "Orçamentos")
        };
        bool tudoFeito = completa && clientes > 0 && servicos > 0 && orcamentos > 0;
        CartaoPassos.Visibility = tudoFeito ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Novo_Click(object sender, RoutedEventArgs e) => abrirOrcamento(null);

    private void Orcamento_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Ultimo u }) abrirOrcamento(u.Orcamento);
    }

    private void Passo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tela }) irPara(tela);
    }
}