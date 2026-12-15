using Vivora.Domain.Kernel;

namespace Vivora.Domain.Notifications;

/// <summary>
/// Notificação (DER §4.1 — versão HU-002): central da plataforma + fila de e-mail (ADR-0009).
/// O destinatário é conta: paciente e profissional recebem o mesmo tipo de mensagem.
/// Event, Channel e DeliveryStatus são texto + CHECK no banco (nunca ENUM nativo — ADR-0004):
/// ck_notifications_event (inclui password_recovery, acrescentado por HU-002, e os eventos de
/// consulta da HU-011), ck_notifications_channel, ck_notifications_delivery_status e
/// ck_notifications_attempts_non_negative. <see cref="LastError"/> nunca contém dado clínico
/// (Premissa VI). Os eventos de consulta carregam <see cref="AppointmentId"/> e obedecem à
/// unicidade por evento-consulta-destinatário-canal do DER §4.1.
/// As transições de entrega são da entidade (Premissa III): <see cref="MarkAsSent"/>,
/// <see cref="RegisterDeliveryFailure"/> e <see cref="CloseAsFailed"/> aplicam a mudança de
/// estado inteira; a política de teto e backoff continua na Application e chega aqui como
/// decisão já tomada (próxima tentativa, ou fechamento quando nula).
/// </summary>
public sealed class Notification
{
    /// <summary>Valores de <see cref="Event"/> aceitos por ck_notifications_event (DER §4.1; o conjunto cresce com as HUs).</summary>
    public static class Events
    {
        public const string PasswordRecovery = "password_recovery";

        public const string AppointmentCreated = "appointment_created";

        public const string AppointmentRescheduled = "appointment_rescheduled";

        public const string AppointmentCancelled = "appointment_cancelled";

        public const string AppointmentReminder = "appointment_reminder";

        /// <summary>True quando o evento pertence ao vocabulário conhecido do domínio.</summary>
        public static bool IsKnown(string? eventType) =>
            eventType is PasswordRecovery or AppointmentCreated or AppointmentRescheduled
                or AppointmentCancelled or AppointmentReminder;

        /// <summary>True quando o evento nasce de uma consulta e carrega a sua identidade (HU-011).</summary>
        public static bool IsAppointmentEvent(string? eventType) =>
            eventType is AppointmentCreated or AppointmentRescheduled
                or AppointmentCancelled or AppointmentReminder;
    }

    /// <summary>Valores de <see cref="Channel"/> aceitos por ck_notifications_channel.</summary>
    public static class Channels
    {
        public const string Email = "email";

        public const string Inbox = "inbox";

        /// <summary>True quando o canal pertence ao vocabulário conhecido do domínio.</summary>
        public static bool IsKnown(string? channel) => channel is Email or Inbox;
    }

    /// <summary>Valores de <see cref="DeliveryStatus"/> aceitos por ck_notifications_delivery_status.</summary>
    public static class DeliveryStatuses
    {
        public const string Pending = "pending";

        public const string Sent = "sent";

        public const string Failed = "failed";
    }

    public Guid Id { get; private set; }

    public Guid RecipientUserId { get; private set; }

    public string Event { get; private set; } = string.Empty;

    public string Channel { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? Body { get; private set; }

    /// <summary>
    /// Conteúdo de entrega do outbox (ADR-0009 item 9 — snapshot; coluna nullable do DER
    /// acrescentada pela HU-002/Fase 4). Guarda a capacidade de uso único do link de
    /// recuperação (o valor cru do token, que NUNCA vive na tabela password_reset_tokens —
    /// só hash, ADR-0007 item 6): expira com o próprio token (±30min) e é limpo no envio.
    /// Proibido conteúdo clínico (Premissa VI).
    /// </summary>
    public string? Payload { get; private set; }

    /// <summary>Consulta de origem dos eventos de agendamento (HU-011); nula em recuperação/credenciamento.</summary>
    public Guid? AppointmentId { get; private set; }

    /// <summary>Momento em que a mensagem vence (lembrete = starts_at − 24h, ADR-0009).</summary>
    public DateTimeOffset ScheduledFor { get; private set; }

    /// <summary>Lida/não lida na central — sempre nula em channel = 'email'.</summary>
    public DateTimeOffset? ReadAt { get; private set; }

    public string DeliveryStatus { get; private set; } = string.Empty;

    public int DeliveryAttempts { get; private set; }

    /// <summary>Próxima tentativa do worker de e-mail; a política de backoff é da aplicação.</summary>
    public DateTimeOffset? NextAttemptAt { get; private set; }

    /// <summary>Diagnóstico do worker — proibido conteúdo clínico (Premissa VI).</summary>
    public string? LastError { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private Notification()
    {
    }

    /// <summary>
    /// Fábrica da notificação pendente: exige identidade, destinatário, evento e canal do
    /// vocabulário conhecido e título não vazio. Nasce sempre pendente, com zero tentativas.
    /// </summary>
    public static Notification Create(
        Guid id, Guid recipientUserId, string eventType, string channel, string title, DateTimeOffset scheduledFor)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A notificação precisa de identidade não vazia.");

        if (recipientUserId == Guid.Empty)
            throw new InvariantViolationException("A notificação precisa do destinatário identificado.");

        if (!Events.IsKnown(eventType))
            throw new InvariantViolationException($"Evento de notificação desconhecido: {eventType}.");

        if (Events.IsAppointmentEvent(eventType))
            throw new InvariantViolationException(
                "Notificação de consulta nasce pela fábrica ParaConsulta, com a consulta identificada.");

        if (!Channels.IsKnown(channel))
            throw new InvariantViolationException($"Canal de notificação desconhecido: {channel}.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvariantViolationException("A notificação precisa de título não vazio.");

        return new Notification
        {
            Id = id,
            RecipientUserId = recipientUserId,
            Event = eventType,
            Channel = channel,
            Title = title,
            ScheduledFor = scheduledFor,
            DeliveryStatus = DeliveryStatuses.Pending,
            DeliveryAttempts = 0,
            CreatedAt = scheduledFor,
            UpdatedAt = scheduledFor,
        };
    }

    /// <summary>
    /// Fábrica da notificação de recuperação de acesso (HU-002 AC5, ADR-0009 item 6): canal
    /// e-mail, vencimento imediato (não é lembrete), estado pendente para o worker. O texto
    /// visível é o snapshot do que o destinatário já vê na plataforma — SEM token/credencial
    /// (SEG-L07/SEG-T03). A capacidade do link (valor cru de uso único, ADR-0007 item 6) só
    /// existe no payload do outbox — nunca na tabela de tokens — e o worker a limpa no envio.
    /// </summary>
    public static Notification ParaRecuperacaoDeAcesso(
        Guid id, Guid recipientUserId, DateTimeOffset agora, string tokenValue)
    {
        if (string.IsNullOrWhiteSpace(tokenValue))
            throw new InvariantViolationException("A notificação de recuperação precisa da capacidade do link.");

        var notification = Create(
            id, recipientUserId, Events.PasswordRecovery, Channels.Email, "Recuperação de acesso", agora);
        notification.Body = "Recebemos um pedido para redefinir sua senha. O link de redefinição chega " +
            "na mensagem de e-mail deste pedido e é válido por pouco tempo. Se você não " +
            "pediu nada, ignore esta mensagem.";
        notification.Payload = tokenValue;
        return notification;
    }

    /// <summary>
    /// Fábrica das comunicações de agendamento (HU-011, ADR-0009/DER §4.1): o evento carrega a
    /// consulta de origem e o snapshot completo (título/corpo com a outra parte e o instante da
    /// consulta já formatados pela Application — aqui só a forma). A linha de inbox nasce
    /// <c>sent</c> (a central é o canal garantido e a mostra quando <c>scheduled_for</c> vence);
    /// a de e-mail nasce <c>pending</c> com o caminho do link no payload, para o worker montar o
    /// endereço absoluto no envio e descartá-lo ao entregar. <paramref name="createdAt"/> é o
    /// instante real de criação — no lembrete pré-criado difere de <paramref name="scheduledFor"/>.
    /// </summary>
    public static Notification ParaConsulta(
        Guid id, Guid recipientUserId, string eventType, string channel, Guid appointmentId,
        string title, string body, DateTimeOffset scheduledFor, DateTimeOffset createdAt, string? linkPath)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A notificação precisa de identidade não vazia.");

        if (recipientUserId == Guid.Empty)
            throw new InvariantViolationException("A notificação precisa do destinatário identificado.");

        if (!Events.IsAppointmentEvent(eventType))
            throw new InvariantViolationException($"Evento de notificação não é de consulta: {eventType}.");

        if (appointmentId == Guid.Empty)
            throw new InvariantViolationException("A notificação de consulta precisa da consulta identificada.");

        if (!Channels.IsKnown(channel))
            throw new InvariantViolationException($"Canal de notificação desconhecido: {channel}.");

        if (string.IsNullOrWhiteSpace(title))
            throw new InvariantViolationException("A notificação precisa de título não vazio.");

        if (string.IsNullOrWhiteSpace(body))
            throw new InvariantViolationException("A notificação de consulta precisa do conteúdo completo.");

        var criadoEm = createdAt.ToUniversalTime();
        var notification = new Notification
        {
            Id = id,
            RecipientUserId = recipientUserId,
            Event = eventType,
            Channel = channel,
            Title = title,
            Body = body,
            Payload = linkPath,
            AppointmentId = appointmentId,
            ScheduledFor = scheduledFor.ToUniversalTime(),
            CreatedAt = criadoEm,
            UpdatedAt = criadoEm,
        };

        if (channel == Channels.Inbox)
        {
            notification.DeliveryStatus = DeliveryStatuses.Sent;
            notification.SentAt = criadoEm;
        }
        else
        {
            notification.DeliveryStatus = DeliveryStatuses.Pending;
        }

        return notification;
    }

    /// <summary>
    /// Entrega concluída no instante dado: marca <c>sent</c>, conta a tentativa bem-sucedida,
    /// registra o envio e descarta a capacidade do payload (limpeza do outbox). Transicionada
    /// a partir de <c>sent</c> é erro de programação — estado terminal.
    /// </summary>
    public void MarkAsSent(DateTimeOffset sentAt)
    {
        EnsureNotSent();

        DeliveryStatus = DeliveryStatuses.Sent;
        DeliveryAttempts += 1;
        SentAt = sentAt;
        NextAttemptAt = null;
        LastError = null;
        Payload = null;
        UpdatedAt = sentAt;
    }

    /// <summary>
    /// Falha de entrega registrada: conta a tentativa e guarda o diagnóstico; a política da
    /// Application decidiu antes o desfecho — com <paramref name="nextAttemptAt"/> a mensagem
    /// volta a <c>pending</c> agendada (retentativa com backoff, payload preservado para a
    /// próxima leitura da capacidade), sem ele fecha em <c>failed</c> no teto de tentativas.
    /// </summary>
    public void RegisterDeliveryFailure(DateTimeOffset at, string error, DateTimeOffset? nextAttemptAt)
    {
        EnsureNotSent();
        EnsureDiagnostic(error);

        DeliveryAttempts += 1;
        LastError = error;
        UpdatedAt = at;

        if (nextAttemptAt is null)
        {
            DeliveryStatus = DeliveryStatuses.Failed;
            NextAttemptAt = null;
        }
        else
        {
            DeliveryStatus = DeliveryStatuses.Pending;
            NextAttemptAt = nextAttemptAt;
        }
    }

    /// <summary>
    /// Fechamento definitivo sem contar tentativa (ex.: evento sem template de e-mail):
    /// marca <c>failed</c>, guarda o diagnóstico e descarta a capacidade — retentar para
    /// sempre não resolveria, e a linha persistida continua sendo o canal garantido.
    /// </summary>
    public void CloseAsFailed(DateTimeOffset at, string error)
    {
        EnsureNotSent();
        EnsureDiagnostic(error);

        DeliveryStatus = DeliveryStatuses.Failed;
        LastError = error;
        Payload = null;
        UpdatedAt = at;
    }

    /// <summary>
    /// Leitura na central (HU-011 AC4): só a linha de inbox tem leitura — a de e-mail nunca é
    /// lida pela central. Relê é idempotente: vale a primeira leitura, sem erro nem reescrita.
    /// </summary>
    public void MarkAsRead(DateTimeOffset now)
    {
        if (Channel != Channels.Inbox)
            throw new InvariantViolationException("Só notificação da central pode ser marcada como lida.");

        if (ReadAt is not null)
            return;

        var lidaEm = now.ToUniversalTime();
        ReadAt = lidaEm;
        UpdatedAt = lidaEm;
    }

    /// <summary>
    /// Re-marca o lembrete para o novo horário (HU-010/HU-011): novo vencimento e novo snapshot.
    /// O e-mail volta a <c>pending</c> mesmo se já disparou — remarcar para longe precisa de um
    /// lembrete novo no novo instante, com o link restaurado no payload; o inbox volta a não
    /// lida e reaparece quando o novo vencimento chegar.
    /// </summary>
    public void RescheduleReminder(
        DateTimeOffset newScheduledFor, string newTitle, string newBody, string? linkPath, DateTimeOffset now)
    {
        if (Event != Events.AppointmentReminder)
            throw new InvariantViolationException("Só o lembrete pode ser re-marcado.");

        ApplyNewSnapshot(newScheduledFor, newTitle, newBody, linkPath, now);
    }

    /// <summary>
    /// Atualiza o aviso de remarcação quando a consulta é remarcada de novo (a unicidade por
    /// evento-consulta do DER §4.1 impede a segunda linha): novo snapshot no lugar, inbox de
    /// volta a não lida e e-mail rearmado para o novo instante.
    /// </summary>
    public void RefreshRescheduleNotice(
        string newTitle, string newBody, string? linkPath, DateTimeOffset now)
    {
        if (Event != Events.AppointmentRescheduled)
            throw new InvariantViolationException("Só o aviso de remarcação pode ser atualizado assim.");

        ApplyNewSnapshot(ScheduledFor, newTitle, newBody, linkPath, now);
    }

    /// <summary>
    /// Verdadeiro quando a linha ainda não foi comunicada a ninguém e pode sumir com o fim da
    /// consulta (cancelamento/realização, HU-011): e-mail não enviado (pendente ou falho) ou
    /// inbox cujo vencimento ainda não chegou — o lembrete já visível/enviado fica como histórico.
    /// </summary>
    public bool CanBeDiscardedBeforeDispatch(DateTimeOffset now) =>
        Channel == Channels.Email
            ? DeliveryStatus != DeliveryStatuses.Sent
            : ScheduledFor > now.ToUniversalTime();

    private void ApplyNewSnapshot(
        DateTimeOffset newScheduledFor, string newTitle, string newBody, string? linkPath, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(newTitle))
            throw new InvariantViolationException("A notificação precisa de título não vazio.");

        if (string.IsNullOrWhiteSpace(newBody))
            throw new InvariantViolationException("A notificação de consulta precisa do conteúdo completo.");

        Title = newTitle;
        Body = newBody;
        ScheduledFor = newScheduledFor.ToUniversalTime();
        UpdatedAt = now.ToUniversalTime();

        if (Channel == Channels.Inbox)
        {
            ReadAt = null;
            return;
        }

        DeliveryStatus = DeliveryStatuses.Pending;
        DeliveryAttempts = 0;
        SentAt = null;
        NextAttemptAt = null;
        LastError = null;
        Payload = linkPath;
    }

    private void EnsureNotSent()
    {
        if (DeliveryStatus == DeliveryStatuses.Sent)
            throw new InvariantViolationException("Notificação já enviada não pode mudar de estado de entrega.");
    }

    private static void EnsureDiagnostic(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
            throw new InvariantViolationException("A falha de entrega precisa de diagnóstico.");
    }
}
