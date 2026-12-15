using Vivora.Application.Clinical.Errors;
using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.Services;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Clinical.UseCases;

/// <summary>
/// Abrir o registro de uma consulta realizada (HU-012 AC3/AC4): só o profissional dono da
/// consulta lê por aqui — é a tela de registro do autor. Consulta inexistente ou de outro
/// profissional devolve o mesmo 404, sem revelar existência; ainda não realizada é 409;
/// realizada sem registro é o 404 próprio que leva a tela ao modo de criação.
/// </summary>
public sealed class ObterRegistroAtendimento(
    IAppointmentForClinicalNoteReader appointmentReader,
    IClinicalNoteRepository noteRepository)
{
    public async Task<Result<RegistroAtendimentoResumo>> ExecuteAsync(
        Guid professionalId, Guid appointmentId, CancellationToken cancellationToken)
    {
        var consulta = await appointmentReader.GetByIdAsync(appointmentId, cancellationToken);
        if (consulta is null || consulta.ProfessionalId != professionalId)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoEncontrada);

        if (!consulta.Realizada)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoRealizada);

        if (!await appointmentReader.HasCareLinkAsync(
                consulta.PatientId, professionalId, cancellationToken))
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.ConsultaNaoEncontrada);

        var registro = await noteRepository.GetByAppointmentIdAsync(consulta.Id, cancellationToken);
        if (registro is null)
            return Result<RegistroAtendimentoResumo>.Fail(ClinicalErrors.RegistroNaoEncontrado);

        return Result<RegistroAtendimentoResumo>.Ok(RegistroAtendimentoResumo.From(registro));
    }
}
