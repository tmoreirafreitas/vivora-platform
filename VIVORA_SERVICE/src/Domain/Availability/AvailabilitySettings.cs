using Vivora.Domain.Kernel;

namespace Vivora.Domain.Availability;

/// <summary>
/// Configuração de disponibilidade do profissional (DER §2.1): uma por profissional — a PK
/// é a FK para a âncora <c>professionals</c>. Guarda a duração padrão do atendimento que
/// recorta a grade semanal em horários livres (ADR-0006 item 2): entre 1 e 480 minutos, a
/// mesma faixa do CHECK físico do banco. A duração vigente no agendamento é congelada na
/// consulta (HU-008) — mudar aqui nunca reescreve o passado.
/// </summary>
public sealed class AvailabilitySettings
{
    public const int MinimumDurationMinutes = 1;

    public const int MaximumDurationMinutes = 480;

    /// <summary>Duração ambiente do produto quando o profissional ainda não configurou (DER §2.1).</summary>
    public const int DefaultDurationMinutes = 30;

    /// <summary>Mesmo id do profissional (PK compartilhada — 1:1 por construção).</summary>
    public Guid ProfessionalId { get; private set; }

    public int AppointmentDurationMinutes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private AvailabilitySettings()
    {
    }

    /// <summary>Fábrica da configuração: exige o profissional e uma duração dentro da faixa física.</summary>
    public static AvailabilitySettings Create(Guid professionalId, int durationMinutes, DateTimeOffset now)
    {
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("A configuração de disponibilidade precisa do profissional identificado.");

        return new AvailabilitySettings
        {
            ProfessionalId = professionalId,
            AppointmentDurationMinutes = RequireValidDuration(durationMinutes),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Troca a duração padrão e marca a atualização; duração inválida não altera o estado.</summary>
    public void ChangeDuration(int durationMinutes, DateTimeOffset updatedAt)
    {
        AppointmentDurationMinutes = RequireValidDuration(durationMinutes);
        UpdatedAt = updatedAt;
    }

    private static int RequireValidDuration(int durationMinutes)
    {
        if (durationMinutes is < MinimumDurationMinutes or > MaximumDurationMinutes)
            throw new InvariantViolationException(
                $"A duração do atendimento precisa estar entre {MinimumDurationMinutes} e {MaximumDurationMinutes} minutos.");

        return durationMinutes;
    }
}
