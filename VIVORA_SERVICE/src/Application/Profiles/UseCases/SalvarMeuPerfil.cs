using Vivora.Domain.Kernel;
using Vivora.Application.Catalog.Repositories;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// AC1/AC4 (HU-004): salvar o próprio perfil numa transação só — substituir o conjunto de
/// especialidades (mesmas linhas do cadastro, DER §1.5) e gravar o local único (criar na
/// primeira configuração, atualizar nas seguintes). Vale em qualquer situação do
/// credenciamento e nunca o altera: perfil publicado reflete a edição imediatamente,
/// sem nova validação do administrador (a publicação é derivada, R09). Especialidade
/// fora do catálogo ativo recusa tudo antes de escrever. Devolve o perfil relido pelo
/// caso de uso de leitura — uma definição só do que o dono vê.
/// </summary>
public sealed class SalvarMeuPerfil(
    ISpecialtyRepository catalogRepository,
    IProfessionalSpecialtyRepository specialtyRepository,
    IProfessionalLocationRepository locationRepository,
    ICredentialingRepository credentialingRepository,
    ObterMeuPerfil obterMeuPerfil,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<MeuPerfilResumo>> ExecuteAsync(
        SalvarMeuPerfilCommand command, CancellationToken cancellationToken)
    {
        var specialtyIds = command.EspecialidadeIds.Distinct().ToList();
        var ativas = await catalogRepository.GetActiveByIdsAsync(specialtyIds, cancellationToken);
        if (specialtyIds.Count == 0 || ativas.Count != specialtyIds.Count)
            return Result<MeuPerfilResumo>.Fail(ProfilesErrors.EspecialidadeInvalida);

        // O dono do JWT é profissional com credenciamento por construção (cadastro transacional).
        var credentialing = await credentialingRepository.GetByProfessionalIdAsync(
            command.ProfessionalId, cancellationToken);
        if (credentialing is null)
            throw new InvariantViolationException(
                $"O profissional {command.ProfessionalId} não possui credenciamento (invariante do cadastro).");

        var professionalId = command.ProfessionalId;
        await ReplaceSpecialtiesAsync(professionalId, specialtyIds, cancellationToken);

        var agora = timeProvider.GetUtcNow();
        var location = await locationRepository.GetByProfessionalIdAsync(
            professionalId, cancellationToken);
        if (location is null)
        {
            await locationRepository.AddAsync(ProfessionalLocation.Create(
                Guid.CreateVersion7(), professionalId,
                command.Endereco, command.Cidade, command.Regiao, agora), cancellationToken);
        }
        else
        {
            location.Update(command.Endereco, command.Cidade, command.Regiao, agora);
        }

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<MeuPerfilResumo>.Fail([.. commit.Errors]);

        return await obterMeuPerfil.ExecuteAsync(professionalId, cancellationToken);
    }

    /// <summary>
    /// Substitui o conjunto de vínculos: remove os que saíram da seleção e adiciona os
    /// que entraram — os mantidos ficam como estão (mesma linha, nenhuma escrita).
    /// </summary>
    private async Task ReplaceSpecialtiesAsync(
        Guid professionalId, IReadOnlyList<Guid> desiredIds, CancellationToken cancellationToken)
    {
        var desired = desiredIds.ToHashSet();
        var currentLinks = await specialtyRepository.ListByProfessionalIdAsync(
            professionalId, cancellationToken);
        var currentIds = currentLinks.Select(link => link.SpecialtyId).ToHashSet();

        var linksToRemove = currentLinks.Where(link => !desired.Contains(link.SpecialtyId)).ToList();
        var linksToAdd = desiredIds
            .Where(id => !currentIds.Contains(id))
            .Select(specialtyId => ProfessionalSpecialty.Create(professionalId, specialtyId))
            .ToList();

        specialtyRepository.RemoveRange(linksToRemove);
        await specialtyRepository.AddRangeAsync(linksToAdd, cancellationToken);
    }
}
