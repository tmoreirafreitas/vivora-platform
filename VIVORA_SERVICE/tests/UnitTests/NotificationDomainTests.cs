using Vivora.Domain.Kernel;
using Vivora.Domain.Notifications;

namespace Vivora.UnitTests;

/// <summary>
/// Premissa III (domínio rico) — Notifications: a entidade é dona das próprias transições
/// de entrega (enviada, falha com retentativa, fechamento sem template); a política de
/// teto/backoff continua na Application e chega como decisão já tomada
/// (próxima tentativa ou fechamento). Status terminal <c>sent</c> não transiciona mais.
/// </summary>
public sealed class NotificationDomainTests
{
    private static readonly Guid RecipientId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private static Notification CriarPendente() => Notification.ParaRecuperacaoDeAcesso(
        Guid.CreateVersion7(), RecipientId, Agora, "capacidade-de-link");

    // ---- Fábrica ------------------------------------------------------------

    [Fact]
    public void Deve_CriarNotificacaoPendente_QuandoDadosValidos()
    {
        var notificacao = Notification.Create(
            Guid.CreateVersion7(), RecipientId,
            Notification.Events.PasswordRecovery, Notification.Channels.Inbox,
            "Recuperação de acesso solicitada", Agora);

        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.Equal(Notification.Channels.Inbox, notificacao.Channel);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeNotificacao_QuandoEventoDesconhecido()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.Create(
            Guid.CreateVersion7(), RecipientId, "evento_inventado",
            Notification.Channels.Email, "Título", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeNotificacao_QuandoCanalDesconhecido()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.Create(
            Guid.CreateVersion7(), RecipientId, Notification.Events.PasswordRecovery,
            "sms", "Título", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeNotificacao_QuandoTituloVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.Create(
            Guid.CreateVersion7(), RecipientId, Notification.Events.PasswordRecovery,
            Notification.Channels.Email, " ", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeNotificacao_QuandoDestinatarioVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.Create(
            Guid.CreateVersion7(), Guid.Empty, Notification.Events.PasswordRecovery,
            Notification.Channels.Email, "Título", Agora));
    }

    [Fact]
    public void Deve_CriarNotificacaoDeRecuperacao_PendenteComCapacidadeNoPayload()
    {
        var notificacao = CriarPendente();

        Assert.Equal(Notification.Events.PasswordRecovery, notificacao.Event);
        Assert.Equal(Notification.Channels.Email, notificacao.Channel);
        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal("capacidade-de-link", notificacao.Payload);
        Assert.Equal(Agora, notificacao.ScheduledFor);
    }

    [Fact]
    public void Deve_RejeitarNotificacaoDeRecuperacao_QuandoTokenVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            Notification.ParaRecuperacaoDeAcesso(Guid.CreateVersion7(), RecipientId, Agora, " "));
    }

    // ---- Transições de entrega ----------------------------------------------

    [Fact]
    public void Deve_MarcarComoEnviada_QuandoMarkAsSentChamado()
    {
        var notificacao = CriarPendente();
        notificacao.RegisterDeliveryFailure(Agora, "smtp-indisponivel", Agora.AddMinutes(1));

        notificacao.MarkAsSent(Agora.AddMinutes(2));

        Assert.Equal(Notification.DeliveryStatuses.Sent, notificacao.DeliveryStatus);
        Assert.Equal(2, notificacao.DeliveryAttempts);
        Assert.Equal(Agora.AddMinutes(2), notificacao.SentAt);
        Assert.Null(notificacao.NextAttemptAt);
        Assert.Null(notificacao.LastError);
        Assert.Null(notificacao.Payload);
        Assert.Equal(Agora.AddMinutes(2), notificacao.UpdatedAt);
    }

    [Fact]
    public void Deve_AgendarRetentativa_QuandoFalhaRegistradaComProximaTentativa()
    {
        var notificacao = CriarPendente();

        notificacao.RegisterDeliveryFailure(Agora, "smtp-indisponivel", Agora.AddMinutes(5));

        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.Equal(Agora.AddMinutes(5), notificacao.NextAttemptAt);
        Assert.Equal("smtp-indisponivel", notificacao.LastError);
        Assert.Equal("capacidade-de-link", notificacao.Payload);
    }

    [Fact]
    public void Deve_FecharEmFalha_QuandoFalhaRegistradaSemProximaTentativa()
    {
        var notificacao = CriarPendente();

        notificacao.RegisterDeliveryFailure(Agora, "smtp-indisponivel", null);

        Assert.Equal(Notification.DeliveryStatuses.Failed, notificacao.DeliveryStatus);
        Assert.Equal(1, notificacao.DeliveryAttempts);
        Assert.Null(notificacao.NextAttemptAt);
    }

    [Fact]
    public void Deve_RejeitarRegistroDeFalha_QuandoDiagnosticoVazio()
    {
        var notificacao = CriarPendente();

        Assert.Throws<InvariantViolationException>(() =>
            notificacao.RegisterDeliveryFailure(Agora, " ", Agora.AddMinutes(1)));
        Assert.Equal(0, notificacao.DeliveryAttempts);
    }

    [Fact]
    public void Deve_FecharSemTemplate_QuandoCloseAsFailedChamado()
    {
        var notificacao = CriarPendente();

        notificacao.CloseAsFailed(Agora, "evento sem template de e-mail: password_recovery");

        Assert.Equal(Notification.DeliveryStatuses.Failed, notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.Null(notificacao.Payload);
        Assert.Equal("evento sem template de e-mail: password_recovery", notificacao.LastError);
        Assert.Equal(Agora, notificacao.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarTransicao_QuandoNotificacaoJaEnviada()
    {
        var notificacao = CriarPendente();
        notificacao.MarkAsSent(Agora);

        Assert.Throws<InvariantViolationException>(() => notificacao.MarkAsSent(Agora.AddMinutes(1)));
        Assert.Throws<InvariantViolationException>(() =>
            notificacao.RegisterDeliveryFailure(Agora.AddMinutes(1), "erro", null));
        Assert.Throws<InvariantViolationException>(() =>
            notificacao.CloseAsFailed(Agora.AddMinutes(1), "erro"));
    }

    // ---- Eventos de consulta (HU-011) ----------------------------------------

    private static readonly Guid ConsultaId = Guid.CreateVersion7();

    private static Notification CriarConfirmacao(string canal) => Notification.ParaConsulta(
        Guid.CreateVersion7(), RecipientId, Notification.Events.AppointmentCreated, canal,
        ConsultaId, "Consulta confirmada", "Sua consulta com Dra. Ana Souza foi confirmada.",
        Agora, Agora, "/minha-conta/consultas");

    private static Notification CriarLembrete(string canal, DateTimeOffset vencimento) => Notification.ParaConsulta(
        Guid.CreateVersion7(), RecipientId, Notification.Events.AppointmentReminder, canal,
        ConsultaId, "Lembrete de consulta", "Sua consulta com Dra. Ana Souza é em breve.",
        vencimento, Agora, "/minha-conta/consultas");

    [Fact]
    public void Deve_NascerEnviadaNaCentral_QuandoNotificacaoDeConsultaForInbox()
    {
        var notificacao = CriarConfirmacao(Notification.Channels.Inbox);

        Assert.Equal(Notification.DeliveryStatuses.Sent, notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.Equal(Agora, notificacao.SentAt);
        Assert.Equal(ConsultaId, notificacao.AppointmentId);
        Assert.Null(notificacao.ReadAt);
    }

    [Fact]
    public void Deve_NascerPendenteComLinkNoPayload_QuandoNotificacaoDeConsultaForEmail()
    {
        var notificacao = CriarConfirmacao(Notification.Channels.Email);

        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal("/minha-conta/consultas", notificacao.Payload);
        Assert.Null(notificacao.SentAt);
    }

    [Fact]
    public void Deve_RejeitarNotificacaoDeConsulta_QuandoConsultaNaoForIdentificada()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.ParaConsulta(
            Guid.CreateVersion7(), RecipientId, Notification.Events.AppointmentCreated,
            Notification.Channels.Inbox, Guid.Empty, "Consulta confirmada", "Corpo.",
            Agora, Agora, null));
    }

    [Fact]
    public void Deve_RejeitarNotificacaoDeConsulta_QuandoEventoNaoForDeConsulta()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.ParaConsulta(
            Guid.CreateVersion7(), RecipientId, Notification.Events.PasswordRecovery,
            Notification.Channels.Inbox, ConsultaId, "Título", "Corpo.",
            Agora, Agora, null));
    }

    [Fact]
    public void Deve_RejeitarCriacaoGenerica_QuandoEventoDeConsultaNaoTrazerConsulta()
    {
        Assert.Throws<InvariantViolationException>(() => Notification.Create(
            Guid.CreateVersion7(), RecipientId, Notification.Events.AppointmentReminder,
            Notification.Channels.Inbox, "Lembrete", Agora));
    }

    [Fact]
    public void Deve_MarcarComoLidaNaCentral_QuandoLeituraForRegistrada()
    {
        var notificacao = CriarConfirmacao(Notification.Channels.Inbox);

        notificacao.MarkAsRead(Agora.AddHours(1));
        notificacao.MarkAsRead(Agora.AddHours(2)); // idempotente: a primeira leitura vale

        Assert.Equal(Agora.AddHours(1), notificacao.ReadAt);
        Assert.Equal(Agora.AddHours(1), notificacao.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarLeitura_QuandoNotificacaoForDeEmail()
    {
        var notificacao = CriarConfirmacao(Notification.Channels.Email);

        Assert.Throws<InvariantViolationException>(() => notificacao.MarkAsRead(Agora));
        Assert.Null(notificacao.ReadAt);
    }

    [Fact]
    public void Deve_ReagendarLembretePendente_QuandoConsultaForRemarcada()
    {
        var notificacao = CriarLembrete(Notification.Channels.Email, Agora.AddDays(3));
        notificacao.RegisterDeliveryFailure(Agora, "smtp-indisponivel", Agora.AddMinutes(5));

        notificacao.RescheduleReminder(
            Agora.AddDays(5), "Lembrete de consulta", "Sua consulta foi remarcada.",
            "/minha-conta/consultas", Agora.AddHours(1));

        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.Equal(Agora.AddDays(5), notificacao.ScheduledFor);
        Assert.Equal("Sua consulta foi remarcada.", notificacao.Body);
        Assert.Null(notificacao.NextAttemptAt);
        Assert.Null(notificacao.LastError);
    }

    [Fact]
    public void Deve_RearmarLembreteJaDisparado_QuandoConsultaForRemarcadaParaLonge()
    {
        var notificacao = CriarLembrete(Notification.Channels.Email, Agora);
        notificacao.MarkAsSent(Agora);
        Assert.Null(notificacao.Payload); // o envio limpa a capacidade

        notificacao.RescheduleReminder(
            Agora.AddDays(7), "Lembrete de consulta", "Novo horário.",
            "/minha-conta/consultas", Agora.AddHours(2));

        Assert.Equal(Notification.DeliveryStatuses.Pending, notificacao.DeliveryStatus);
        Assert.Equal(0, notificacao.DeliveryAttempts);
        Assert.Null(notificacao.SentAt);
        Assert.Equal("/minha-conta/consultas", notificacao.Payload); // link restaurado p/ o novo disparo
    }

    [Fact]
    public void Deve_TornarLembreteNaoLidoDeNovo_QuandoConsultaForRemarcada()
    {
        var notificacao = CriarLembrete(Notification.Channels.Inbox, Agora);
        notificacao.MarkAsRead(Agora);

        notificacao.RescheduleReminder(
            Agora.AddDays(7), "Lembrete de consulta", "Novo horário.",
            "/minha-conta/consultas", Agora.AddHours(1));

        Assert.Equal(Agora.AddDays(7), notificacao.ScheduledFor);
        Assert.Null(notificacao.ReadAt);
        Assert.Equal(Notification.DeliveryStatuses.Sent, notificacao.DeliveryStatus);
    }

    [Fact]
    public void Deve_RejeitarRemarcacaoDeLembrete_QuandoEventoNaoForLembrete()
    {
        var notificacao = CriarConfirmacao(Notification.Channels.Inbox);

        Assert.Throws<InvariantViolationException>(() => notificacao.RescheduleReminder(
            Agora.AddDays(1), "Título", "Corpo.", null, Agora));
    }

    [Fact]
    public void Deve_AtualizarAvisoDeRemarcacao_QuandoConsultaForRemarcadaDeNovo()
    {
        var notificacao = Notification.ParaConsulta(
            Guid.CreateVersion7(), RecipientId, Notification.Events.AppointmentRescheduled,
            Notification.Channels.Inbox, ConsultaId, "Consulta remarcada", "Primeira remarcação.",
            Agora, Agora, "/minha-conta/consultas");
        notificacao.MarkAsRead(Agora);

        notificacao.RefreshRescheduleNotice(
            "Consulta remarcada", "Segunda remarcação.", "/minha-conta/consultas", Agora.AddDays(1));

        Assert.Equal("Segunda remarcação.", notificacao.Body);
        Assert.Null(notificacao.ReadAt);
        Assert.Equal(Agora.AddDays(1), notificacao.UpdatedAt);
    }

    [Fact]
    public void Deve_PoderSerDescartadoAntesDoDisparo_QuandoLembreteAindaNaoFoiDisparado()
    {
        Assert.True(CriarLembrete(Notification.Channels.Email, Agora.AddDays(1))
            .CanBeDiscardedBeforeDispatch(Agora));
        Assert.True(CriarLembrete(Notification.Channels.Inbox, Agora.AddDays(1))
            .CanBeDiscardedBeforeDispatch(Agora));
    }

    [Fact]
    public void Deve_NaoPoderSerDescartado_QuandoLembreteJaFoiDisparado()
    {
        var emailEnviado = CriarLembrete(Notification.Channels.Email, Agora);
        emailEnviado.MarkAsSent(Agora);
        Assert.False(emailEnviado.CanBeDiscardedBeforeDispatch(Agora.AddHours(1)));

        // Lembrete da central já vencido já apareceu para o destinatário — fica como histórico.
        Assert.False(CriarLembrete(Notification.Channels.Inbox, Agora)
            .CanBeDiscardedBeforeDispatch(Agora.AddHours(1)));
    }
}
