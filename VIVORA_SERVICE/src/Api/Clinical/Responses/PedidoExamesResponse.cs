namespace Vivora.Api.Clinical.Responses;

/// <summary>
/// O pedido de exames (HU-014 AC1): paciente e autor identificados, exames e instruções
/// vigentes e a data do pedido.
/// </summary>
/// <param name="Id">Identidade do pedido.</param>
/// <param name="PacienteId">Paciente titular do prontuário.</param>
/// <param name="AutorId">Autor do pedido.</param>
/// <param name="Exames">Exame(s) pedidos.</param>
/// <param name="Instrucoes">Instruções ao paciente; nulas quando ausentes.</param>
/// <param name="CriadoEm">Instante de criação (UTC).</param>
/// <param name="AtualizadoEm">Instante da última edição (UTC).</param>
/// <param name="ConsultaId">Atendimento de origem (HU-015 AC4); nulo no pedido avulso.</param>
public sealed record PedidoExamesResponse(
    Guid Id, Guid PacienteId, Guid AutorId, string Exames, string? Instrucoes,
    DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, Guid? ConsultaId);
