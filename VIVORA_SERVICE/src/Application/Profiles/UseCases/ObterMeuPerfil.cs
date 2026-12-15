using Vivora.Domain.Kernel;
using Vivora.Application.Catalog.Repositories;
using Vivora.Application.Profiles.Policies;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Application.Profiles.Services;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// AC1/AC5 (HU-004): o profissional autenticado consulta o próprio perfil editável —
/// especialidades já vinculadas, local único (quando configurado), situação do
/// credenciamento e os derivados completo/publicado. O dono vem sempre do access JWT
/// (a borda extrai o sub). Profissional sem credenciamento ou sem conta é estado
/// impossível (o cadastro grava tudo na mesma transação): invariante violada, não erro
/// de negócio. Consultas em lote, sem N+1: vínculos e catálogo por conjunto de ids.
/// </summary>
public sealed class ObterMeuPerfil(
    ICredentialingRepository credentialingRepository,
    IProfessionalLocationRepository locationRepository,
    IProfessionalSpecialtyRepository specialtyRepository,
    ISpecialtyRepository catalogRepository,
    IProfessionalDisplayNameReader displayNameReader)
{
    public async Task<Result<MeuPerfilResumo>> ExecuteAsync(
        Guid professionalId, CancellationToken cancellationToken)
    {
        var credentialing = await credentialingRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        if (credentialing is null)
            throw new InvariantViolationException(
                $"O profissional {professionalId} não possui credenciamento (invariante do cadastro).");

        var displayName = await displayNameReader.GetDisplayNameAsync(
            professionalId, cancellationToken);
        if (displayName is null)
            throw new InvariantViolationException(
                $"O profissional {professionalId} não possui conta de acesso (invariante M4).");

        var location = await locationRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        var links = await specialtyRepository.ListByProfessionalIdAsync(
            professionalId, cancellationToken);
        var catalog = await catalogRepository.GetByIdsAsync(
            links.Select(link => link.SpecialtyId).ToList(), cancellationToken);

        var completo = ProfilePublicationPolicy.IsComplete(
            hasLocation: location is not null, specialtyCount: links.Count);
        var publicado = ProfilePublicationPolicy.IsPublished(
            credentialing.Status, hasLocation: location is not null, specialtyCount: links.Count);

        return Result<MeuPerfilResumo>.Ok(new MeuPerfilResumo(
            displayName,
            credentialing.Status,
            completo,
            publicado,
            ProfileSummaryBuilder.SummarizeSpecialties(links, catalog),
            ProfileSummaryBuilder.SummarizeLocation(location)));
    }
}
