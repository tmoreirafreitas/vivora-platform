using System.Globalization;
using Vivora.Domain.Notifications;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Monta as comunicações de agendamento (HU-011, ADR-0009 item 9/DER §4.1): o snapshot de cada
/// evento — título e corpo com a outra parte e o instante da consulta já formatado no fuso do
/// profissional — nos dois canais e para os dois lados, conforme o mapa do painel. O texto mora
/// aqui (Scheduling conhece a consulta); o canal de e-mail só compõe a mensagem a partir do
/// snapshot gravado. Sem dado clínico jamais (Premissa VI): nome da outra parte e horário.
/// </summary>
public sealed class MontarNotificacoesDeConsulta(
    IProfessionalDisplayNamesReader professionalNames,
    IPatientDisplayNamesReader patientNames,
    IProfessionalAppointmentTimezoneReader timezones)
{
    private const string LinkPaciente = "/minha-conta/consultas";
    private const string LinkProfissional = "/minha-conta/agenda";

    private static readonly CultureInfo CulturaPtBr = CultureInfo.GetCultureInfo("pt-BR");

    private sealed record Lado(Guid Destinatario, string NomeOutraParte, string Link);

    private sealed record Contexto(Lado Paciente, Lado Profissional, string Quando);

    private sealed record Textos(string TituloPaciente, string CorpoPaciente, string TituloProfissional, string CorpoProfissional);

    /// <summary>Confirmação (AC1) + lembrete pré-criado 24h antes (AC2), os dois lados nos dois canais.</summary>
    public async Task<IReadOnlyList<Notification>> ParaConsultaConfirmadaAsync(
        Appointment consulta, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var contexto = await MontarContextoAsync(consulta, cancellationToken);
        var notificacoes = new List<Notification>();
        AdicionarPar(notificacoes, consulta, Notification.Events.AppointmentCreated, agora, agora,
            contexto,
            new Textos(
                "Consulta confirmada",
                $"Sua consulta com {contexto.Paciente.NomeOutraParte} foi confirmada para {contexto.Quando}.",
                "Nova consulta agendada",
                $"Você tem uma nova consulta com {contexto.Profissional.NomeOutraParte} marcada para {contexto.Quando}."));

        AdicionarPar(notificacoes, consulta, Notification.Events.AppointmentReminder,
            consulta.StartsAt.AddHours(-24), agora, contexto, TextosLembrete(contexto));
        return notificacoes;
    }

    /// <summary>Aviso de cancelamento (AC3): só o outro lado, nos dois canais — quem cancela já sabe.</summary>
    public async Task<IReadOnlyList<Notification>> ParaConsultaCanceladaAsync(
        Appointment consulta, Guid autorCancelamento, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        var contexto = await MontarContextoAsync(consulta, cancellationToken);
        var notificacoes = new List<Notification>();
        if (autorCancelamento == consulta.PatientId)
        {
            AdicionarLado(notificacoes, consulta, Notification.Events.AppointmentCancelled, agora, agora,
                contexto.Profissional, "Consulta cancelada",
                $"A consulta com {contexto.Profissional.NomeOutraParte} marcada para {contexto.Quando} foi cancelada.");
        }
        else
        {
            AdicionarLado(notificacoes, consulta, Notification.Events.AppointmentCancelled, agora, agora,
                contexto.Paciente, "Consulta cancelada",
                $"A consulta com {contexto.Paciente.NomeOutraParte} marcada para {contexto.Quando} foi cancelada.");
        }

        return notificacoes;
    }

    /// <summary>
    /// Sincroniza as linhas de lembrete com o novo horário (remarcação): as existentes são
    /// re-marcadas no domínio (vencimento novo, rearmadas se já dispararam) e as que faltarem
    /// — consulta antiga sem lembrete, por exemplo — voltam como linhas novas para gravar.
    /// </summary>
    public async Task<IReadOnlyList<Notification>> SincronizarLembretesAsync(
        IReadOnlyList<Notification> existentes, Appointment consulta, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        var contexto = await MontarContextoAsync(consulta, cancellationToken);
        var textos = TextosLembrete(contexto);
        var vencimento = consulta.StartsAt.AddHours(-24);
        var novas = new List<Notification>();

        foreach (var (lado, titulo, corpo) in LadosComTextos(contexto, textos))
        {
            foreach (var canal in new[] { Notification.Channels.Inbox, Notification.Channels.Email })
            {
                var existente = existentes.FirstOrDefault(n =>
                    n.RecipientUserId == lado.Destinatario && n.Channel == canal);
                if (existente is null)
                    novas.Add(Criar(consulta, Notification.Events.AppointmentReminder, canal, lado, titulo, corpo, vencimento, agora));
                else
                    existente.RescheduleReminder(vencimento, titulo, corpo, lado.Link, agora);
            }
        }

        return novas;
    }

    /// <summary>
    /// Sincroniza o aviso de remarcação: o existente é atualizado no lugar (a unicidade
    /// evento-consulta do DER §4.1 impede a segunda linha) e o que faltar volta para gravar.
    /// </summary>
    public async Task<IReadOnlyList<Notification>> SincronizarAvisoRemarcacaoAsync(
        IReadOnlyList<Notification> existentes, Appointment consulta, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        var contexto = await MontarContextoAsync(consulta, cancellationToken);
        var textos = TextosRemarcacao(contexto);
        var novas = new List<Notification>();

        foreach (var (lado, titulo, corpo) in LadosComTextos(contexto, textos))
        {
            foreach (var canal in new[] { Notification.Channels.Inbox, Notification.Channels.Email })
            {
                var existente = existentes.FirstOrDefault(n =>
                    n.RecipientUserId == lado.Destinatario && n.Channel == canal);
                if (existente is null)
                    novas.Add(Criar(consulta, Notification.Events.AppointmentRescheduled, canal, lado, titulo, corpo, agora, agora));
                else
                    existente.RefreshRescheduleNotice(titulo, corpo, lado.Link, agora);
            }
        }

        return novas;
    }

    /// <summary>
    /// Lembretes que ainda não foram comunicados a ninguém e somem com o fim da consulta
    /// (cancelamento/realização): o caso de uso os remove na mesma transação do encerramento.
    /// </summary>
    public IReadOnlyList<Notification> LembretesParaDescartar(
        IReadOnlyList<Notification> existentes, DateTimeOffset agora) =>
        existentes
            .Where(n => n.Event == Notification.Events.AppointmentReminder
                && n.CanBeDiscardedBeforeDispatch(agora))
            .ToList();

    private static Textos TextosLembrete(Contexto contexto) => new(
        "Lembrete de consulta",
        $"Lembrete: sua consulta com {contexto.Paciente.NomeOutraParte} é em {contexto.Quando}.",
        "Lembrete de consulta",
        $"Lembrete: sua consulta com {contexto.Profissional.NomeOutraParte} é em {contexto.Quando}.");

    private static Textos TextosRemarcacao(Contexto contexto) => new(
        "Consulta remarcada",
        $"Sua consulta com {contexto.Paciente.NomeOutraParte} foi remarcada para {contexto.Quando}.",
        "Consulta remarcada",
        $"A consulta com {contexto.Profissional.NomeOutraParte} foi remarcada para {contexto.Quando}.");

    private static IEnumerable<(Lado Lado, string Titulo, string Corpo)> LadosComTextos(Contexto contexto, Textos textos)
    {
        yield return (contexto.Paciente, textos.TituloPaciente, textos.CorpoPaciente);
        yield return (contexto.Profissional, textos.TituloProfissional, textos.CorpoProfissional);
    }

    private async Task<Contexto> MontarContextoAsync(Appointment consulta, CancellationToken cancellationToken)
    {
        var nomesProfissional = await professionalNames.GetDisplayNamesByIdsAsync(
            [consulta.ProfessionalId], cancellationToken);
        var nomesPaciente = await patientNames.GetDisplayNamesByIdsAsync(
            [consulta.PatientId], cancellationToken);
        var fuso = await timezones.GetTimezoneAsync(consulta.ProfessionalId, cancellationToken)
            ?? TimeZoneInfo.Utc;
        var quando = TimeZoneInfo.ConvertTime(consulta.StartsAt, fuso)
            .ToString("dddd, dd 'de' MMMM 'de' yyyy 'às' HH:mm", CulturaPtBr);

        var nomeProfissional = nomesProfissional.GetValueOrDefault(consulta.ProfessionalId, "o profissional");
        var nomePaciente = nomesPaciente.GetValueOrDefault(consulta.PatientId, "o paciente");
        return new Contexto(
            new Lado(consulta.PatientId, nomeProfissional, LinkPaciente),
            new Lado(consulta.ProfessionalId, nomePaciente, LinkProfissional),
            quando);
    }

    private static void AdicionarPar(
        List<Notification> notificacoes, Appointment consulta, string evento,
        DateTimeOffset vencimento, DateTimeOffset agora, Contexto contexto, Textos textos)
    {
        foreach (var (lado, titulo, corpo) in LadosComTextos(contexto, textos))
            AdicionarLado(notificacoes, consulta, evento, vencimento, agora, lado, titulo, corpo);
    }

    private static void AdicionarLado(
        List<Notification> notificacoes, Appointment consulta, string evento,
        DateTimeOffset vencimento, DateTimeOffset agora, Lado lado, string titulo, string corpo)
    {
        notificacoes.Add(Criar(consulta, evento, Notification.Channels.Inbox, lado, titulo, corpo, vencimento, agora));
        notificacoes.Add(Criar(consulta, evento, Notification.Channels.Email, lado, titulo, corpo, vencimento, agora));
    }

    private static Notification Criar(
        Appointment consulta, string evento, string canal, Lado lado,
        string titulo, string corpo, DateTimeOffset vencimento, DateTimeOffset agora) =>
        Notification.ParaConsulta(
            Guid.CreateVersion7(), lado.Destinatario, evento, canal, consulta.Id,
            titulo, corpo, vencimento, agora, lado.Link);
}
