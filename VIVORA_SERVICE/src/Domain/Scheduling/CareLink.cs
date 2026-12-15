using Vivora.Domain.Kernel;

namespace Vivora.Domain.Scheduling;

/// <summary>
/// Vínculo de atendimento (DER §2.5): a linha que declara que este paciente e este profissional
/// têm uma relação de cuidado — nasce quando a primeira consulta entre os dois é agendada (HU-008
/// AC6) e é permanente por construção: sem status, sem edição e sem exclusão, sobrevive ao
/// cancelamento. É a base de permissão do prontuário (HU-013); o par é único no banco
/// (<c>ux_care_links_pair</c>). Propriedade de Scheduling (ADR-0001/R6).
/// </summary>
public sealed class CareLink
{
    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    public Guid ProfessionalId { get; private set; }

    /// <summary>Instante do primeiro agendamento do par — o vínculo não tem atualização posterior.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private CareLink()
    {
    }

    /// <summary>Fábrica do vínculo: paciente e profissional identificados e distintos.</summary>
    public static CareLink Create(Guid id, Guid patientId, Guid professionalId, DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O vínculo de atendimento precisa de identidade não vazia.");
        if (patientId == Guid.Empty)
            throw new InvariantViolationException("O vínculo de atendimento precisa do paciente identificado.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O vínculo de atendimento precisa do profissional identificado.");
        if (patientId == professionalId)
            throw new InvariantViolationException("Paciente e profissional de um vínculo precisam ser contas distintas.");

        return new CareLink
        {
            Id = id,
            PatientId = patientId,
            ProfessionalId = professionalId,
            CreatedAt = createdAt,
        };
    }
}
