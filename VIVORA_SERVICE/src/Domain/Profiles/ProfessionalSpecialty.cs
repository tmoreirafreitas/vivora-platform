using Vivora.Domain.Kernel;

namespace Vivora.Domain.Profiles;

/// <summary>
/// Especialidade que o profissional atende (DER §1.5): PK composta (professional_id,
/// specialty_id) — o mesmo conjunto de linhas serve ao cadastro (HU-003) e ao perfil (HU-004),
/// uma única vez, sem duplicar entre "cadastro" e "perfil". O índice inverso
/// ux_professional_specialties_specialty cobre o caminho da busca (HU-006).
/// </summary>
public sealed class ProfessionalSpecialty
{
    public Guid ProfessionalId { get; private set; }

    public Guid SpecialtyId { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private ProfessionalSpecialty()
    {
    }

    /// <summary>Fábrica do vínculo: exige profissional e especialidade identificados.</summary>
    public static ProfessionalSpecialty Create(Guid professionalId, Guid specialtyId)
    {
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O vínculo precisa do profissional identificado.");

        if (specialtyId == Guid.Empty)
            throw new InvariantViolationException("O vínculo precisa da especialidade identificada.");

        return new ProfessionalSpecialty
        {
            ProfessionalId = professionalId,
            SpecialtyId = specialtyId,
        };
    }
}
