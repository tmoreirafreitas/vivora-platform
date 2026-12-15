using Vivora.Domain.Clinical;

namespace Vivora.Application.Clinical.Responses;

/// <summary>
/// O registro de atendimento como a borda e o frontend consomem (HU-012 AC1/AC3): autor,
/// paciente e consulta identificados, o conteúdo vigente e os instantes da versão atual —
/// edição substitui o conteúdo no lugar, sem versões antigas expostas.
/// </summary>
/// <param name="Id">Identidade do registro.</param>
/// <param name="AppointmentId">Consulta realizada de origem.</param>
/// <param name="PatientId">Paciente do registro (titular do prontuário).</param>
/// <param name="ProfessionalId">Autor do registro.</param>
/// <param name="Content">Texto livre vigente (já aparado).</param>
/// <param name="CreatedAt">Instante de criação (UTC).</param>
/// <param name="UpdatedAt">Instante da última edição (UTC).</param>
public sealed record RegistroAtendimentoResumo(
    Guid Id, Guid AppointmentId, Guid PatientId, Guid ProfessionalId,
    string Content, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    /// <summary>Resumo a partir da entidade de domínio.</summary>
    public static RegistroAtendimentoResumo From(ClinicalNote note) => new(
        note.Id, note.AppointmentId, note.PatientId, note.ProfessionalId,
        note.Content, note.CreatedAt, note.UpdatedAt);
}
