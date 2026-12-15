using Vivora.Application.Clinical.Commands;
using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Application.Kernel;
using Vivora.Domain.Clinical;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Editar o registro de atendimento (HU-012 AC3): só o autor edita, e o conteúdo novo
/// substitui o vigente no lugar — a leitura comum do prontuário passa a ver a versão mais
/// recente. Consulta de outro profissional devolve o mesmo 404 de inexistente; registro
/// inexistente ou de outro autor, o 404 próprio, sem revelar autoria alheia. A guarda de
/// autor mora no domínio; aqui só se responde <c>Result</c> ao fluxo previsível.
/// </summary>
public sealed class EditarRegistroAtendimento(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<RegistroAtendimentoResumo>> ExecuteAsync(
        EditarRegistroAtendimentoCommand command, CancellationToken cancellationToken)
    {
        var conteudo = command.Content?.Trim() ?? string.Empty;
        if (conteudo.Length == 0 || conteudo.Length > ClinicalNote.MaxContentLength)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConteudoInvalido);

        var consulta = await appointmentReader.GetByIdAsync(command.AppointmentId, cancellationToken);
        if (consulta is null || consulta.ProfessionalId != command.ProfessionalId)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoEncontrada);

        if (!consulta.Realizada)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoRealizada);

        if (!await appointmentReader.HasCareLinkAsync(
                consulta.PatientId, command.ProfessionalId, cancellationToken))
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoEncontrada);

        var registro = await noteRepository.GetByAppointmentIdTrackedAsync(
            consulta.Id, cancellationToken);
        if (registro is null || registro.ProfessionalId != command.ProfessionalId)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.RegistroNaoEncontrado);

        registro.UpdateContent(command.ProfessionalId, conteudo, timeProvider.GetUtcNow());

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<RegistroAtendimentoResumo>.Fail([.. commit.Errors]);

        return Result<RegistroAtendimentoResumo>.Ok(RegistroAtendimentoResumo.From(registro));
    }
}
