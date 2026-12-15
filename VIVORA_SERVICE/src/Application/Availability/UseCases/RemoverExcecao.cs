using Vivora.Application.Availability.Errors;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// Remover um bloqueio pontual do próprio profissional (HU-007 AC4): excluir a linha reabre
/// os horários do período na leitura seguinte. Exceção de outro profissional e exceção
/// inexistente devolvem o mesmo não-encontrado — a existência alheia nunca é revelada
/// (anti-enumeração); o dono vem sempre do sub do JWT.
/// </summary>
public sealed class RemoverExcecao(
    IAvailabilityExceptionRepository exceptionRepository,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> ExecuteAsync(
        Guid professionalId, Guid exceptionId, CancellationToken cancellationToken)
    {
        var excecao = await exceptionRepository.GetByIdAsync(exceptionId, cancellationToken);
        if (excecao is null || excecao.ProfessionalId != professionalId)
            return Result.Fail(AvailabilityErrors.ExcecaoNaoEncontrada);

        await exceptionRepository.RemoveAsync(excecao, cancellationToken);
        var commit = await unitOfWork.CommitAsync(cancellationToken);
        return commit.IsFailure ? Result.Fail([.. commit.Errors]) : Result.Ok();
    }
}
