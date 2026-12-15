using Vivora.Domain.Kernel;

namespace Vivora.Domain.Availability;

/// <summary>
/// Exceção pontual de disponibilidade (DER §2.3): folga, feriado ou bloqueio sobre um intervalo
/// absoluto concreto, persistido em UTC e interpretado no fuso do profissional para exibição.
/// Remover a exceção é excluir a linha — os horários do período voltam a ficar livres (HU-007
/// AC4). A exceção nunca cancela consulta: bloquear período com consulta marcada é recusado pelo
/// caso de uso antes de esta entidade existir (HU-007 AC3).
/// </summary>
public sealed class AvailabilityException
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    public Guid ProfessionalId { get; private set; }

    /// <summary>Um dos valores de <see cref="AvailabilityExceptionType"/>.</summary>
    public string ExceptionType { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    /// <summary>Texto opcional para o próprio profissional; em branco vira nulo, nunca texto vazio.</summary>
    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private AvailabilityException()
    {
    }

    /// <summary>Fábrica da exceção: tipo válido, intervalo não vazio e motivo aparado (em branco vira nulo).</summary>
    public static AvailabilityException Create(
        Guid id, Guid professionalId, string exceptionType,
        DateTimeOffset startsAt, DateTimeOffset endsAt, string? reason, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A exceção de disponibilidade precisa de identidade não vazia.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("A exceção de disponibilidade precisa do profissional identificado.");
        if (!AvailabilityExceptionType.IsValid(exceptionType))
            throw new InvariantViolationException("O tipo da exceção de disponibilidade é inválido.");
        if (endsAt <= startsAt)
            throw new InvariantViolationException("A exceção de disponibilidade precisa terminar depois de começar.");

        return new AvailabilityException
        {
            Id = id,
            ProfessionalId = professionalId,
            ExceptionType = exceptionType,
            StartsAt = startsAt,
            EndsAt = endsAt,
            Reason = TrimOrNull(reason),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Sobreposição de intervalos semiabertos [início, fim): tocar na borda não é sobrepor —
    /// um bloqueio até 12:00 e outro a partir das 12:00 convivem.
    /// </summary>
    public bool Overlaps(DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        StartsAt < endsAt && startsAt < EndsAt;

    private static string? TrimOrNull(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}
