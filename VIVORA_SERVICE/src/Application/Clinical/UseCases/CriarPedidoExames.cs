using Vivora.Application.Clinical.Commands;
using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Policies;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Clinical;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Criar o pedido de exames (HU-014 AC1/AC3): a qualquer momento do vínculo de atendimento,
/// avulso ou vinculado a um atendimento realizado do par (HU-015 AC4). Sem vínculo — ou
/// paciente inexistente — devolve o mesmo 404 do prontuário, sem confirmar existência (R04).
/// Os limites dos textos são do domínio; aqui viram <c>Result</c> tipado por campo.
/// </summary>
public sealed class CriarPedidoExames(
    IAppointmentForClinicalNoteReader appointmentReader,
    IExamRequestRepository examRequestRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<PedidoExamesResumo>> ExecuteAsync(
        CriarPedidoExamesCommand command, CancellationToken cancellationToken)
    {
        var invalidos = PedidoExamesTextosPolicy.Validar(command.Exams, command.Instructions);
        if (invalidos.Count > 0)
            return Result<PedidoExamesResumo>.Fail([.. invalidos]);

        if (!await appointmentReader.HasCareLinkAsync(command.PatientId, command.ProfessionalId, cancellationToken))
            return Result<PedidoExamesResumo>.Fail(ClinicalErrors.ProntuarioNaoEncontrado);

        var vinculoInvalido = await ValidarAtendimentoAsync(command, cancellationToken);
        if (vinculoInvalido is not null)
            return Result<PedidoExamesResumo>.Fail(vinculoInvalido);

        var pedido = Montar(command, timeProvider.GetUtcNow());
        await examRequestRepository.AddAsync(pedido, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<PedidoExamesResumo>.Fail([.. commit.Errors]);

        return Result<PedidoExamesResumo>.Ok(PedidoExamesResumo.From(pedido));
    }

    // HU-015 AC4: o atendimento indicado precisa ser deste par — inexistente ou de outro par
    // devolvem o mesmo 404, sem confirmar existência — e já realizado.
    private async Task<AppError?> ValidarAtendimentoAsync(
        CriarPedidoExamesCommand command, CancellationToken cancellationToken)
    {
        if (command.AppointmentId is not { } appointmentId)
            return null;

        var consulta = await appointmentReader.GetByIdAsync(appointmentId, cancellationToken);
        if (consulta is null
            || consulta.PatientId != command.PatientId
            || consulta.ProfessionalId != command.ProfessionalId)
            return ClinicalErrors.ConsultaNaoEncontrada;

        return consulta.Realizada ? null : ClinicalErrors.ConsultaNaoRealizadaParaPedido;
    }

    // Exams não é nulo aqui: a política de textos recusa exames ausentes ou em branco.
    private static ExamRequest Montar(CriarPedidoExamesCommand command, DateTimeOffset agora) =>
        command.AppointmentId is { } appointmentId
            ? ExamRequest.CreateForAppointment(
                Guid.CreateVersion7(), command.PatientId, command.ProfessionalId, appointmentId,
                command.Exams!, command.Instructions, agora)
            : ExamRequest.Create(
                Guid.CreateVersion7(), command.PatientId, command.ProfessionalId,
                command.Exams!, command.Instructions, agora);
}
