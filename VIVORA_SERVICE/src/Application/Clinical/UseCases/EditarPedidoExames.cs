using Vivora.Application.Clinical.Commands;
using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Policies;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Editar o pedido de exames (HU-014): só o autor, que substitui exames e instruções no
/// lugar — sem histórico de versões. Pedido inexistente, de outro paciente ou de outro autor
/// devolvem o mesmo 404 (anti-enumeração); os limites dos textos viram erros por campo.
/// </summary>
public sealed class EditarPedidoExames(
    IExamRequestRepository examRequestRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<PedidoExamesResumo>> ExecuteAsync(
        EditarPedidoExamesCommand command, CancellationToken cancellationToken)
    {
        var invalidos = PedidoExamesTextosPolicy.Validar(command.Exams, command.Instructions);
        if (invalidos.Count > 0)
            return Result<PedidoExamesResumo>.Fail([.. invalidos]);

        var pedido = await examRequestRepository.GetForAuthorTrackedAsync(
            command.PatientId, command.ExamRequestId, command.ProfessionalId, cancellationToken);
        if (pedido is null)
            return Result<PedidoExamesResumo>.Fail(ClinicalErrors.PedidoExamesNaoEncontrado);

        // Exams não é nulo aqui: a política acima recusa exames ausentes ou em branco.
        pedido.UpdateContent(command.ProfessionalId, command.Exams!, command.Instructions, timeProvider.GetUtcNow());

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<PedidoExamesResumo>.Fail([.. commit.Errors]);

        return Result<PedidoExamesResumo>.Ok(PedidoExamesResumo.From(pedido));
    }
}
