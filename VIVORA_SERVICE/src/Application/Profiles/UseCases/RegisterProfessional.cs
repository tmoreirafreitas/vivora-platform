using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Catalog.Repositories;
using Vivora.Application.Identity.Responses;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Services;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// AC1–AC3 (HU-003): cadastro de profissional numa transação só — a conta (user + âncora +
/// sessão imediata) é provisionada pelo contrato do Identity e o credenciamento pending, os
/// vínculos com as especialidades do catálogo e o envio inicial são escritos por este módulo.
/// A conta nasce pendente de validação e já usável (ADR-0007): só a publicação na busca espera
/// o approved (HU-005/HU-006). Especialidade fora do catálogo ativo recusa o cadastro inteiro
/// ANTES de provisionar qualquer conta; e-mail duplicado devolve o erro tipado da HU-002.
/// </summary>
public sealed class RegisterProfessional(
    ISpecialtyRepository specialtyRepository,
    IProfessionalAccountProvisioner accountProvisioner,
    ICredentialingRepository credentialingRepository,
    IProfessionalSpecialtyRepository professionalSpecialtyRepository,
    ICredentialingSubmissionRepository credentialingSubmissionRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<SessaoEmitida>> ExecuteAsync(
        RegisterProfessionalCommand command,
        CancellationToken cancellationToken)
    {
        // AC2: a seleção precisa estar dentro do catálogo ativo — ids repetidos contam uma
        // vez só (a PK composta de professional_specialties recusaria o par duplicado).
        var specialtyIds = command.SpecialtyIds.Distinct().ToList();
        var ativas = await specialtyRepository.GetActiveByIdsAsync(
            specialtyIds, cancellationToken);
        if (specialtyIds.Count == 0 || ativas.Count != specialtyIds.Count)
            return Result<SessaoEmitida>.Fail(ProfilesErrors.EspecialidadeInvalida);

        // AC1/AC3: conta + âncora + sessão pelo contrato do Identity (sem consolidar ainda).
        var email = command.Email.Trim().ToLowerInvariant();
        var provisao = await accountProvisioner.ProvisionWithSessionAsync(
            command.FullName, email, command.Password, cancellationToken);
        if (provisao.IsFailure)
            return Result<SessaoEmitida>.Fail([.. provisao.Errors]);

        var professionalId = provisao.Value.UsuarioId;
        var agora = timeProvider.GetUtcNow();

        // AC1: credenciamento nasce pending pela fábrica do Domínio (conselho/registro
        // aparados e validados lá; a borda já exigiu não vazio).
        await credentialingRepository.AddAsync(ProfessionalCredentialing.Create(
            professionalId, command.CouncilName, command.CouncilRegistration, agora), cancellationToken);

        var vinculos = specialtyIds
            .Select(specialtyId => ProfessionalSpecialty.Create(professionalId, specialtyId))
            .ToList();
        await professionalSpecialtyRepository.AddRangeAsync(vinculos, cancellationToken);

        // Primeiro envio do histórico append-only (DER §1.7): o ato de cadastrar submeteu.
        await credentialingSubmissionRepository.AddAsync(
            CredentialingSubmission.Create(Guid.CreateVersion7(), professionalId, agora), cancellationToken);

        // Transação única: falhou qualquer escrita (inclusive a corrida do e-mail único,
        // mapeada pelo unit of work), nada do cadastro fica gravado.
        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<SessaoEmitida>.Fail([.. commit.Errors]);

        return provisao;
    }
}
