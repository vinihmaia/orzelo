using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Orzelo.Data;
using Orzelo.Servicos;

namespace Orzelo.Telas;

// Um serviço aprovado, com ou sem horário marcado
public record ItemAgenda(Orcamento Orcamento, Compromisso? Compromisso)
{
    private static readonly CultureInfo BR = new("pt-BR");

    public string ClienteNome => Orcamento.ClienteNome;
    public string Servicos => string.Join(", ", Orcamento.Itens.Select(i => i.Nome));
    public bool Concluido => Compromisso?.Concluido == true;
    public bool Atrasado => Compromisso is { Concluido: false } c && c.Inicio.Date < DateTime.Today;
    public bool Atencao => Compromisso is null || Atrasado;

    public string Dia
    {
        get
        {
            if (Compromisso is null) return "Sem data";
            var dia = Compromisso.Inicio.Date;
            if (dia == DateTime.Today) return "Hoje";
            if (dia == DateTime.Today.AddDays(1)) return "Amanhã";
            string texto = Compromisso.Inicio.ToString("ddd, dd/MM", BR).Replace(".", "");
            return char.ToUpper(texto[0]) + texto[1..];
        }
    }

    public string Hora => Compromisso is null ? "marque o dia" : Compromisso.Inicio.ToString("HH:mm") + (Atrasado ? " · passou" : "");
}

public partial class TelaAgenda : UserControl
{
    private List<ItemAgenda> todos = new();
    private ItemAgenda? atual;

    public TelaAgenda()
    {
        InitializeComponent();
        Carregar();
    }

    private void Carregar()
    {
        var agenda = AgendaRepo.Listar(Contas.IdAtual);
        todos = OrcamentoRepo.Listar(Contas.IdAtual).Where(o => o.Status == "Aprovado")
            .Select(o => new ItemAgenda(o, agenda.GetValueOrDefault(o.Id)))
            .OrderBy(i => i.Compromisso?.Inicio ?? DateTime.MinValue)   // sem data primeiro, para não esquecer
            .ToList();

        int semData = todos.Count(i => i.Compromisso is null);
        int hoje = todos.Count(i => !i.Concluido && i.Compromisso?.Inicio.Date == DateTime.Today);
        Contagem.Text = $"Hoje: {hoje} · sem data: {semData}";
        Filtrar();
    }

    private void Filtro_Click(object sender, RoutedEventArgs e) => Filtrar();

    private void Filtrar()
    {
        bool aFazer = AFazer.IsChecked == true;
        var lista = todos.Where(i => i.Concluido != aFazer).ToList();
        if (!aFazer) lista.Reverse();   // concluídos: o mais recente em cima
        Lista.ItemsSource = lista;
        Vazio.Text = aFazer ? "Nenhum serviço para fazer. Quando um orçamento for aprovado, ele aparece aqui." : "Nenhum serviço concluído ainda.";
        Vazio.Visibility = lista.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Lista_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Lista.SelectedItem is ItemAgenda i) Mostrar(i);
    }

    private void Mostrar(ItemAgenda i)
    {
        atual = i;
        Dica.Visibility = Visibility.Collapsed;
        Detalhe.Visibility = Visibility.Visible;
        var cliente = ClienteRepo.Listar(Contas.IdAtual).FirstOrDefault(c => c.Id == i.Orcamento.ClienteId);
        Nome.Text = $"{i.Orcamento.NumeroTexto} · {i.ClienteNome}";
        Contato.Text = string.Join("\n", new[] { cliente?.WhatsApp, cliente?.Endereco }.Where(t => !string.IsNullOrEmpty(t)));
        ListaServicos.Text = string.Join("\n", i.Orcamento.Itens.Select(s => $"• {s.Quantidade:0.##} × {s.Nome}"));
        Dia.SelectedDate = i.Compromisso?.Inicio.Date;
        TxtHora.Text = i.Compromisso?.Inicio.ToString("HH:mm") ?? "09:00";
        BtnConcluir.Content = i.Concluido ? "Reabrir" : "Concluir";
        BtnConcluir.Visibility = BtnTirar.Visibility = i.Compromisso is null ? Visibility.Collapsed : Visibility.Visible;
        Mensagem.Text = "";
    }

    // Aceita "14:30", "14h30", "1430", "9" e "9h"
    private static bool LerHora(string texto, out TimeOnly hora)
    {
        string t = texto.Trim().ToLowerInvariant().Replace('h', ':').TrimEnd(':');
        return TimeOnly.TryParseExact(t, new[] { "H:mm", "HH:mm", "HHmm", "%H", "HH" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out hora);
    }

    private void Salvar_Click(object sender, RoutedEventArgs e)
    {
        if (atual is null) return;
        if (Dia.SelectedDate is not { } dia) { Escrever("Escolha o dia.", "Erro"); return; }
        if (!LerHora(TxtHora.Text, out var hora)) { Escrever("Confira a hora. Exemplo: 14:30", "Erro"); TxtHora.Focus(); return; }

        var inicio = dia.Date + hora.ToTimeSpan();
        var outro = todos.FirstOrDefault(i => i.Orcamento.Id != atual.Orcamento.Id && !i.Concluido && i.Compromisso?.Inicio == inicio);
        AgendaRepo.Salvar(Contas.IdAtual, new Compromisso { OrcamentoId = atual.Orcamento.Id, Inicio = inicio, Concluido = atual.Concluido });
        Recarregar();
        // Avisa, mas não impede: você pode ter ajudante
        if (outro != null) Escrever($"Salvo. Atenção: {outro.ClienteNome} está no mesmo horário.", "Erro");
        else Escrever("Horário salvo.", "Sucesso");
    }

    private void Concluir_Click(object sender, RoutedEventArgs e)
    {
        if (atual?.Compromisso is not { } c) return;
        bool concluir = !c.Concluido;
        AgendaRepo.Salvar(Contas.IdAtual, new Compromisso { OrcamentoId = c.OrcamentoId, Inicio = c.Inicio, Concluido = concluir });
        Recarregar();
        Escrever(concluir ? "Serviço concluído!" : "Serviço reaberto.", "Sucesso");
    }

    private void Tirar_Click(object sender, RoutedEventArgs e)
    {
        if (atual is null) return;
        AgendaRepo.Remover(Contas.IdAtual, atual.Orcamento.Id);
        Recarregar();
        Escrever("Tirado da agenda. O orçamento continua aprovado.", "Sucesso");
    }

    private void Recarregar()
    {
        long id = atual!.Orcamento.Id;
        Carregar();
        if (todos.FirstOrDefault(i => i.Orcamento.Id == id) is { } mesmo) Mostrar(mesmo);
    }

    private void Escrever(string texto, string cor)
    {
        Mensagem.Text = texto;
        Mensagem.SetResourceReference(TextBlock.ForegroundProperty, cor);
    }
}