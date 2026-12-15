using Vivora.Domain.Kernel;
using Vivora.Application.Catalog.Repositories;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Policies;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Application.Profiles.Services;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// AC2/AC3/AC5 (HU-004): a visão pública do perfil, acessível a qualquer visitante.
/// Só existe quando publicado (aprovado + completo, política única de Profiles): fora
/// disso — inclusive profissional inexistente — devolve o mesmo não-encontrado, sem
/// revelar se o cadastro existe ou está pendente (anti-enumeração). O resumo carrega
/// apenas nome, especialidades e local: e-mail, conselho e dado clínico nunca saem.
/// O dono validado consulta o mesmo endpoint e recebe o mesmo resumo (AC5).
/// </summary>
public sealed class ObterPerfilPublico(
    ICredentialingRepository credentialingRepository,
    IProfessionalLocationRepository locationRepository,
    IProfessionalSpecialtyRepository specialtyRepository,
    ISpecialtyRepository catalogRepository,
    IProfessionalDisplayNameReader displayNameReader)
{
    public async Task<Result<PerfilPublicoResumo>> ExecuteAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var credentialing = await credentialingRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        if (credentialing is null)
            return Result<PerfilPublicoResumo>.Fail(ProfilesErrors.PerfilNaoEncontrado);

        var location = await locationRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        var links = await specialtyRepository.ListByProfessionalIdAsync(
            professionalId, cancellationToken);

        if (!ProfilePublicationPolicy.IsPublished(
                credentialing.Status,
                hasLocation: location is not null,
                specialtyCount: links.Count))
            return Result<PerfilPublicoResumo>.Fail(ProfilesErrors.PerfilNaoEncontrado);

        var displayName = await displayNameReader.GetDisplayNameAsync(
            professionalId, cancellationToken);
        if (displayName is null)
            throw new InvariantViolationException(
                $"O perfil publicado {professionalId} não possui conta de acesso (invariante M4).");

        var catalog = await catalogRepository.GetByIdsAsync(
            links.Select(link => link.SpecialtyId).ToList(), cancellationToken);

        // Não nulo: IsPublished acima já exigiu hasLocation — o resumo público sempre
        // carrega o local, por construção do contrato.
        var local = ProfileSummaryBuilder.SummarizeLocation(location)!;

        return Result<PerfilPublicoResumo>.Ok(new PerfilPublicoResumo(
            displayName,
            ProfileSummaryBuilder.SummarizeSpecialties(links, catalog),
            local));
    }
}
