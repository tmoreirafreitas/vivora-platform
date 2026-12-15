namespace Vivora.Application.Clinical.Services;

/// <summary>
/// Consulta na medida do registro de atendimento (contrato consumidor de Clinical sobre
/// Scheduling, ADR-0001/R4): o Clinical precisa saber de quem é a consulta, se ela já foi
/// marcada como realizada e se existe vínculo entre paciente e profissional — nunca lê a
/// tabela <c>care_links</c> nem a entidade de Scheduling.
/// </summary>
/// <param name="Id">Identidade da consulta.</param>
/// <param name="PatientId">Paciente da consulta.</param>
/// <param name="ProfessionalId">Profissional da consulta.</param>
/// <param name="Realizada">Verdadeiro somente quando a consulta está marcada como realizada.</param>
/// <param name="StartsAt">Início absoluto (UTC) da consulta.</param>
/// <param name="EndsAt">Fim absoluto (UTC) da consulta.</param>
public sealed record AppointmentForClinicalNote(
    Guid Id, Guid PatientId, Guid ProfessionalId, bool Realizada,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt);

/// <summary>Leitura da consulta e do vínculo na fronteira de Scheduling para o Clinical.</summary>
public interface IAppointmentForClinicalNoteReader
{
    /// <summary>A consulta pelo id, sem revelar dono; nula quando inexistente.</summary>
    Task<AppointmentForClinicalNote?> GetByIdAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>Existe vínculo de atendimento entre este paciente e este profissional (R03/R04)?</summary>
    Task<bool> HasCareLinkAsync(Guid patientId, Guid professionalId, CancellationToken cancellationToken);
}
