using Vivora.Application.Clinical.Services;
using Vivora.Application.Scheduling.Repositories;
using Vivora.Domain.Scheduling;

namespace Vivora.Infrastructure.Scheduling.Services;

/// <summary>
/// Adaptador do contrato consumidor do Clinical (HU-012, ADR-0001/R2): lê a consulta e o
/// vínculo pelas portas de Scheduling e devolve só o resumo que o registro de atendimento
/// consome — a entidade de domínio de Scheduling nunca atravessa a fronteira.
/// </summary>
internal sealed class AppointmentForClinicalNoteReader(IAppointmentRepository appointmentRepository)
    : IAppointmentForClinicalNoteReader
{
    public async Task<AppointmentForClinicalNote?> GetByIdAsync(
        Guid appointmentId, CancellationToken cancellationToken)
    {
        var consulta = await appointmentRepository.GetByIdAsync(appointmentId, cancellationToken);
        if (consulta is null)
            return null;

        return new AppointmentForClinicalNote(
            consulta.Id, consulta.PatientId, consulta.ProfessionalId,
            consulta.Status == AppointmentStatus.Completed,
            consulta.StartsAt, consulta.EndsAt);
    }

    public Task<bool> HasCareLinkAsync(
        Guid patientId, Guid professionalId, CancellationToken cancellationToken) =>
        appointmentRepository.ExistsCareLinkAsync(patientId, professionalId, cancellationToken);
}
