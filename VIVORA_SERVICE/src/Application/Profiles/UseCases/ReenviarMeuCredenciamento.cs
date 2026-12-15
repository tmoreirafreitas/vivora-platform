using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// Reenvio do credenciamento rejeitado (HU-005 AC4): o profissional corrige conselho e
/// registro, o cadastro volta a pending numa nova linha do histórico de envios e reaparece
/// na fila do administrador — tudo na mesma transação. Pendente já aguarda análise e
/// aprovado não precisa reenviar: os dois saem pelo erro tipado. O dono vem sempre do access
/// JWT (a borda extrai o sub). Especialidades e local já são editáveis a qualquer momento
/// pelo meu perfil (HU-004) e não fazem parte deste ato.
/// </summary>
public sealed class ReenviarMeuCredenciamento(
    ICredentialingRepository credentialingRepository,
    ICredentialingSubmissionRepository submissionRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<CredenciamentoResumo>> ExecuteAsync(
        ReenviarMeuCredenciamentoCommand command, CancellationToken cancellationToken)
    {
        // O dono do JWT é profissional com credenciamento por construção (cadastro transacional).
        var credenciamento = await credentialingRepository.GetByProfessionalIdTrackedAsync(
            command.ProfessionalId, cancellationToken);
        if (credenciamento is null)
            throw new InvariantViolationException(
                $"O profissional {command.ProfessionalId} não possui credenciamento (invariante do cadastro).");

        if (credenciamento.Status != CredentialingStatus.Rejected)
            return Result<CredenciamentoResumo>.Fail(ProfilesErrors.CredenciamentoNaoRejeitado);

        var agora = timeProvider.GetUtcNow();
        credenciamento.Resubmit(command.NomeConselho, command.RegistroConselho, agora);
        await submissionRepository.AddAsync(
            CredentialingSubmission.Create(Guid.CreateVersion7(), command.ProfessionalId, agora),
            cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<CredenciamentoResumo>.Fail([.. commit.Errors]);

        return Result<CredenciamentoResumo>.Ok(CredenciamentoResumo.From(credenciamento, null));
    }
}
