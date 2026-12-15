using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// Aprovação de credenciamento pendente pelo administrador (HU-005 AC2): o status muda para
/// approved e a análise fica registrada com o autor na mesma transação. Aprovar não escreve
/// em nenhum outro lugar — a publicação do perfil na busca é derivada do approved quando o
/// perfil está completo (HU-004/R09). Profissional inexistente ou já analisado neste ciclo
/// sai pelo erro tipado, nunca por exceção.
/// </summary>
public sealed class AprovarCredenciamento(
    ICredentialingRepository credentialingRepository,
    ICredentialingReviewRepository reviewRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<CredenciamentoResumo>> ExecuteAsync(
        AprovarCredenciamentoCommand command, CancellationToken cancellationToken)
    {
        var credenciamento = await credentialingRepository.GetByProfessionalIdTrackedAsync(
            command.ProfessionalId, cancellationToken);
        if (credenciamento is null)
            return Result<CredenciamentoResumo>.Fail(ProfilesErrors.CredenciamentoNaoEncontrado);

        if (credenciamento.Status != CredentialingStatus.Pending)
            return Result<CredenciamentoResumo>.Fail(ProfilesErrors.CredenciamentoNaoPendente);

        var agora = timeProvider.GetUtcNow();
        credenciamento.Approve(agora);
        await reviewRepository.AddAsync(CredentialingReview.Create(
            Guid.CreateVersion7(), command.ProfessionalId, command.AdminId,
            CredentialingDecision.Approved, null, agora), cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<CredenciamentoResumo>.Fail([.. commit.Errors]);

        return Result<CredenciamentoResumo>.Ok(CredenciamentoResumo.From(credenciamento, null));
    }
}
