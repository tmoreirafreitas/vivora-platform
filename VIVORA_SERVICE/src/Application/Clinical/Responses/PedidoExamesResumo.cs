using Vivora.Domain.Clinical;

namespace Vivora.Application.Clinical.Responses;

/// <summary>
/// O pedido de exames como a borda e o frontend consomem (HU-014 AC1): paciente e autor
/// identificados, exames e instruções vigentes e os instantes da versão atual — a edição
/// substitui no lugar. O nome de exibição do autor vem na leitura do prontuário.
/// </summary>
/// <param name="Id">Identidade do pedido.</param>
/// <param name="PatientId">Paciente titular do prontuário.</param>
/// <param name="AuthorId">Autor do pedido.</param>
/// <param name="Exams">Exame(s) pedidos (aparados).</param>
/// <param name="Instructions">Instruções ao paciente; nulas quando ausentes.</param>
/// <param name="CreatedAt">Instante de criação (UTC) — a data do pedido.</param>
/// <param name="UpdatedAt">Instante da última edição (UTC).</param>
/// <param name="AppointmentId">Atendimento de origem (HU-015 AC4); nulo no pedido avulso.</param>
public sealed record PedidoExamesResumo(
    Guid Id, Guid PatientId, Guid AuthorId, string Exams, string? Instructions,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? AppointmentId)
{
    /// <summary>Resumo a partir da entidade de domínio.</summary>
    public static PedidoExamesResumo From(ExamRequest request) => new(
        request.Id, request.PatientId, request.ProfessionalId, request.ExamsText,
        request.InstructionsText, request.CreatedAt, request.UpdatedAt, request.AppointmentId);
}
