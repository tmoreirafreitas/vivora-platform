using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Catalog;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Services;

/// <summary>
/// Montagem compartilhada dos resumos de perfil (HU-004): as leituras do dono e a pública
/// descrevem os mesmos vínculos e o mesmo local — um único lugar traduz entidade →
/// resumo, para as duas visões nunca divergirem sobre o que o paciente vê (AC5).
/// </summary>
internal static class ProfileSummaryBuilder
{
    /// <summary>
    /// Especialidades vinculadas na ordem de exibição do catálogo (nome, código) — a lista
    /// do catálogo já chega ordenada pelo repositório; vínculo sem linha no catálogo é
    /// estado impossível (FK RESTRICT) e simplesmente não aparece.
    /// </summary>
    public static IReadOnlyList<EspecialidadeVinculadaResumo> SummarizeSpecialties(
        IReadOnlyList<ProfessionalSpecialty> links, IReadOnlyList<Specialty> catalog)
    {
        var linkedIds = links.Select(link => link.SpecialtyId).ToHashSet();
        return catalog
            .Where(specialty => linkedIds.Contains(specialty.Id))
            .Select(specialty => new EspecialidadeVinculadaResumo(
                specialty.Id, specialty.Code, specialty.Name))
            .ToList();
    }

    public static LocalAtendimentoResumo? SummarizeLocation(ProfessionalLocation? location) =>
        location is null
            ? null
            : new LocalAtendimentoResumo(location.Address, location.City, location.Region);
}
