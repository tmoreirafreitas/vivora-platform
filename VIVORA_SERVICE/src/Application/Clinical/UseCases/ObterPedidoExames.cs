using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Abrir o pedido de exames para edição (HU-014): só o autor o lê avulso — inexistente, de
/// outro paciente ou de outro autor devolvem o mesmo 404, sem confirmar existência. Os demais
/// profissionais com vínculo o veem pela leitura do prontuário (AC2).
/// </summary>
public sealed class ObterPedidoExames(IExamRequestRepository examRequestRepository)
{
    public async Task<Result<PedidoExamesResumo>> ExecuteAsync(
        Guid professionalId, Guid patientId, Guid examRequestId, CancellationToken cancellationToken)
    {
        var pedido = await examRequestRepository.GetForAuthorAsync(
            patientId, examRequestId, professionalId, cancellationToken);

        return pedido is null
            ? Result<PedidoExamesResumo>.Fail(ClinicalErrors.PedidoExamesNaoEncontrado)
            : Result<PedidoExamesResumo>.Ok(PedidoExamesResumo.From(pedido));
    }
}
