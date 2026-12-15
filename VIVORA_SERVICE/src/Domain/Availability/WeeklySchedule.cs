using Vivora.Domain.Kernel;

namespace Vivora.Domain.Availability;

/// <summary>
/// Uma faixa da grade semanal recorrente (DER §2.2): dia da semana ISO-8601 (1 = segunda …
/// 7 = domingo) e faixa de horário de relógio local, sem fuso — interpretada no timezone do
/// profissional ao expandir para a janela (ADR-0006 item 6). Múltiplas faixas no mesmo dia
/// são múltiplas linhas (manhã e tarde). A sobreposição entre faixas do mesmo dia é regra do
/// conjunto (caso de uso devolve Result); aqui a entidade protege só a própria forma.
/// </summary>
public sealed class WeeklySchedule
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    public Guid ProfessionalId { get; private set; }

    /// <summary>Dia ISO-8601: 1 = segunda … 7 = domingo (convenção do DER §2.2).</summary>
    public int Weekday { get; private set; }

    /// <summary>Relógio local de início (coluna <c>time</c>, DER §2.2) — interpretado no fuso do profissional.</summary>
    public TimeOnly StartTime { get; private set; }

    /// <summary>Relógio local de fim (coluna <c>time</c>, DER §2.2).</summary>
    public TimeOnly EndTime { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private WeeklySchedule()
    {
    }

    /// <summary>Fábrica da faixa: identidade e profissional não vazios, dia em 1–7 e fim posterior ao início.</summary>
    public static WeeklySchedule Create(
        Guid id, Guid professionalId, int weekday, TimeOnly startTime, TimeOnly endTime, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A faixa da grade precisa de identidade não vazia.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("A faixa da grade precisa do profissional identificado.");
        if (weekday is < 1 or > 7)
            throw new InvariantViolationException("O dia da grade precisa estar entre 1 (segunda) e 7 (domingo).");
        if (endTime <= startTime)
            throw new InvariantViolationException("A faixa da grade precisa terminar depois de começar.");

        return new WeeklySchedule
        {
            Id = id,
            ProfessionalId = professionalId,
            Weekday = weekday,
            StartTime = startTime,
            EndTime = endTime,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
