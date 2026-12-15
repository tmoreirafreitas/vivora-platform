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
/// Criar o registro de atendimento (HU-012 AC1/AC2/AC4): só sobre consulta do próprio
/// profissional já marcada como realizada e com vínculo de atendimento vigente. Consulta
/// inexistente ou de outro profissional devolve o mesmo 404, sem revelar existência;
/// ainda não realizada é 409 tipado; segunda criação sobre a mesma consulta é 409 — o
/// caminho dela é a edição. A guarda de conteúdo mora no domínio; aqui só se responde
/// <c>Result</c> ao fluxo previsível.
/// </summary>
public sealed class CriarRegistroAtendimento(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result<RegistroAtendimentoResumo>> ExecuteAsync(
        CriarRegistroAtendimentoCommand command, CancellationToken cancellationToken)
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

        if (await noteRepository.GetByAppointmentIdAsync(consulta.Id, cancellationToken) is not null)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.RegistroJaExiste);

        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), consulta.PatientId, command.ProfessionalId,
            consulta.Id, conteudo, timeProvider.GetUtcNow());
        await noteRepository.AddAsync(registro, cancellationToken);

        var commit = await unitOfWork.CommitAsync(cancellationToken);
        if (commit.IsFailure)
            return Result<RegistroAtendimentoResumo>.Fail([.. commit.Errors]);

        return Result<RegistroAtendimentoResumo>.Ok(RegistroAtendimentoResumo.From(registro));
    }
}
