using Vivora.Application.Kernel;
using Vivora.Application.Notifications.Repositories;
using Vivora.Application.Scheduling.Commands;
using Vivora.Application.Scheduling.Errors;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.Services;
using Vivora.Domain.Kernel;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.UseCases;

/// <summary>
/// Marcar uma consulta como realizada pela agenda do profissional (HU-009 AC4/AC5): só consulta
/// agendada do próprio profissional, em qualquer data — a futura do critério de aceitação ou a
/// passada pendente de conclusão. O instante fica registrado em <c>completed_at</c>, o gatilho
/// que libera o registro do atendimento (HU-012). Consulta inexistente ou de outro profissional
/// devolve o mesmo 404, sem revelar existência; já encerrada, 409 tipado. A guarda de estado
/// mora no domínio; aqui só se responde <c>Result</c> ao fluxo previsível.
/// </summary>
public sealed class MarcarConsultaRealizada(
    IAppointmentRepository appointmentRepository,
    INotificationRepository notificacaoRepository,
    MontarNotificacoesDeConsulta montarNotificacoes,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<ConsultaEncerradaResumo>> ExecuteAsync(
        MarcarConsultaRealizadaCommand command, CancellationToken cancellationToken)
    {
        var consulta = await appointmentRepository.GetByIdAndProfessionalIdTrackedAsync(
            command.AppointmentId, command.ProfessionalId, cancellationToken);
        if (consulta is null)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaNaoEncontrada);

        if (consulta.Status != AppointmentStatus.Scheduled)
            return Result<ConsultaEncerradaResumo>.Fail(SchedulingErrors.ConsultaJaEncerrada);

        var agora = timeProvider.GetUtcNow();
        consulta.MarkAsCompleted(agora);

        // Consulta encerrada não recebe lembrete futuro: o pendente sai na mesma transação
        // (HU-011); o já disparado fica como histórico.
        var existentes = await notificacaoRepository.ListTrackedByAppointmentAsync(
            consulta.Id, cancellationToken);
        var lembretesParaDescartar = montarNotificacoes.LembretesParaDescartar(existentes, agora);
        notificacaoRepository.RemoveRange(lembretesParaDescartar);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<ConsultaEncerradaResumo>.Fail([.. commit.Errors]);

        return Result<ConsultaEncerradaResumo>.Ok(new ConsultaEncerradaResumo(
            consulta.Id, consulta.PatientId, consulta.StartsAt, consulta.EndsAt, consulta.Status));
    }
}
