using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// Rejeição de credenciamento pendente pelo administrador (HU-005 AC3): o status muda para
/// rejected e o motivo obrigatório fica registrado na análise, na mesma transação — é ele
/// que o profissional lê na própria área para corrigir os dados e reenviar. A conta continua
/// utilizável (AC5): só a publicação na busca espera uma aprovação. Profissional inexistente
/// ou já analisado neste ciclo sai pelo erro tipado, nunca por exceção.
/// </summary>
public sealed class RejeitarCredenciamento(
    ICredentialingRepository credentialingRepository,
    ICredentialingReviewRepository reviewRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<CredenciamentoResumo>> ExecuteAsync(
        RejeitarCredenciamentoCommand command, CancellationToken cancellationToken)
    {
        var credenciamento = await credentialingRepository.GetByProfessionalIdTrackedAsync(
            command.ProfessionalId, cancellationToken);
        if (credenciamento is null)
            return Result<CredenciamentoResumo>.Fail(ProfilesErrors.CredenciamentoNaoEncontrado);

        if (credenciamento.Status != CredentialingStatus.Pending)
            return Result<CredenciamentoResumo>.Fail(ProfilesErrors.CredenciamentoNaoPendente);

        var agora = timeProvider.GetUtcNow();
        credenciamento.Reject(agora);
        await reviewRepository.AddAsync(CredentialingReview.Create(
            Guid.CreateVersion7(), command.ProfessionalId, command.AdminId,
            CredentialingDecision.Rejected, command.Motivo, agora), cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<CredenciamentoResumo>.Fail([.. commit.Errors]);

        return Result<CredenciamentoResumo>.Ok(
            CredenciamentoResumo.From(credenciamento, command.Motivo.Trim()));
    }
}
