using Vivora.Domain.Kernel;

namespace Vivora.Domain.Scheduling;

/// <summary>
/// Consulta agendada (DER §2.4): o intervalo absoluto em UTC com a duração congelada no ato do
/// agendamento a partir da disponibilidade vigente (ADR-0006 item 2) — mudar a grade ou a duração
/// depois nunca reescreve o passado. Nasce <c>scheduled</c> (confirmação imediata, HU-008) e o
/// vínculo com o paciente nasce na mesma operação. A não-sobreposição não mora aqui: é garantida
/// pelas duas restrições EXCLUDE do banco (ADR-0005) sobre a coluna gerada derivada do status.
/// </summary>
public sealed class Appointment
{
    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Duração (minutos) congelada no agendamento; coerente com o intervalo por invariante.</summary>
    public int DurationMinutes { get; private set; }

    /// <summary>Um dos valores de <see cref="AppointmentStatus"/>.</summary>
    public string Status { get; private set; } = string.Empty;

    public Guid? CancelledByUserId { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private Appointment()
    {
    }

    /// <summary>
    /// Fábrica da consulta confirmada: paciente e profissional identificados e distintos,
    /// intervalo não vazio e duração positiva exatamente igual ao intervalo — o instante sai
    /// normalizado para UTC, nunca com o offset de um fuso (o banco guarda absolutos).
    /// </summary>
    public static Appointment Create(
        Guid id, Guid patientId, Guid professionalId,
        DateTimeOffset startsAt, DateTimeOffset endsAt, int durationMinutes, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A consulta precisa de identidade não vazia.");
        if (patientId == Guid.Empty)
            throw new InvariantViolationException("A consulta precisa do paciente identificado.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("A consulta precisa do profissional identificado.");
        if (patientId == professionalId)
            throw new InvariantViolationException("Paciente e profissional de uma consulta precisam ser contas distintas.");
        if (endsAt <= startsAt)
            throw new InvariantViolationException("A consulta precisa terminar depois de começar.");
        if (durationMinutes <= 0 || DurationOf(startsAt, endsAt) != durationMinutes)
            throw new InvariantViolationException("A duração congelada da consulta precisa corresponder ao intervalo agendado.");

        var inicioUtc = startsAt.ToUniversalTime();
        return new Appointment
        {
            Id = id,
            PatientId = patientId,
            ProfessionalId = professionalId,
            StartsAt = inicioUtc,
            EndsAt = inicioUtc.AddMinutes(durationMinutes),
            DurationMinutes = durationMinutes,
            Status = AppointmentStatus.Scheduled,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Cancela a consulta agendada (HU-009): quem cancela é uma das partes — paciente ou
    /// profissional — e o ato fica registrado com autor e instante (a paridade é CHECK do banco,
    /// DER §2.4). Cancelada, a consulta sai da garantia de não-conflito (a <c>active_range</c>
    /// esvazia) e o horário volta a ficar livre. Estado encerrado não cancela de novo: é defesa
    /// de invariante, não fluxo esperado.
    /// </summary>
    public void Cancel(Guid cancelledByUserId, DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Scheduled)
            throw new InvariantViolationException("Só uma consulta agendada pode ser cancelada.");
        if (cancelledByUserId == Guid.Empty
            || (cancelledByUserId != PatientId && cancelledByUserId != ProfessionalId))
            throw new InvariantViolationException("Quem cancela a consulta precisa ser o paciente ou o profissional dela.");

        var canceladaEm = now.ToUniversalTime();
        Status = AppointmentStatus.Cancelled;
        CancelledByUserId = cancelledByUserId;
        CancelledAt = canceladaEm;
        UpdatedAt = canceladaEm;
    }

    /// <summary>
    /// Marca a consulta agendada como realizada (HU-009 AC4): o instante do ato fica registrado
    /// e o status <c>completed</c> é o gatilho que libera o registro do atendimento (HU-012).
    /// Realizada, a consulta sai da garantia de não-conflito como a cancelada. Estado encerrado
    /// não realiza de novo: é defesa de invariante, não fluxo esperado.
    /// </summary>
    public void MarkAsCompleted(DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Scheduled)
            throw new InvariantViolationException("Só uma consulta agendada pode ser marcada como realizada.");

        var realizadaEm = now.ToUniversalTime();
        Status = AppointmentStatus.Completed;
        CompletedAt = realizadaEm;
        UpdatedAt = realizadaEm;
    }

    /// <summary>
    /// Remarca a consulta agendada para outro horário do mesmo profissional (HU-010): a MESMA
    /// consulta troca de intervalo — identidade, partes e status ficam; a duração é a do novo ato
    /// (congelada de novo, como na criação) e o instante sai normalizado para UTC. Trocar o
    /// intervalo é o que libera o horário antigo e captura o novo: a não-sobreposição continua
    /// garantida pelas EXCLUDE sobre a coluna gerada, e a transação do caso de uso é quem torna
    /// os dois lados um só ato. Estado encerrado não remarca: é defesa de invariante.
    /// </summary>
    public void Reschedule(
        DateTimeOffset startsAt, DateTimeOffset endsAt, int durationMinutes, DateTimeOffset now)
    {
        if (Status != AppointmentStatus.Scheduled)
            throw new InvariantViolationException("Só uma consulta agendada pode ser remarcada.");
        if (endsAt <= startsAt)
            throw new InvariantViolationException("A consulta precisa terminar depois de começar.");
        if (durationMinutes <= 0 || DurationOf(startsAt, endsAt) != durationMinutes)
            throw new InvariantViolationException("A duração congelada da consulta precisa corresponder ao intervalo agendado.");

        var inicioUtc = startsAt.ToUniversalTime();
        StartsAt = inicioUtc;
        EndsAt = inicioUtc.AddMinutes(durationMinutes);
        DurationMinutes = durationMinutes;
        UpdatedAt = now.ToUniversalTime();
    }

    /// <summary>
    /// Sobreposição de intervalos semiabertos [início, fim): tocar na borda não é sobrepor — uma
    /// consulta até 11:30 e outra a partir das 11:30 convivem (a mesma semântica '[)' do tstzrange).
    /// </summary>
    public bool Overlaps(DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        StartsAt < endsAt && startsAt < EndsAt;

    private static int DurationOf(DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        (int)(endsAt - startsAt).TotalMinutes;
}
