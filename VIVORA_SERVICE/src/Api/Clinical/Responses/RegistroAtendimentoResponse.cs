namespace Vivora.Api.Clinical.Responses;

/// <summary>
/// Registro de atendimento salvo (HU-012 AC1/AC3): autor, paciente e consulta identificados
/// e o conteúdo vigente após aparar — a prova de que o registro entrou no prontuário único.
/// </summary>
/// <param name="Id">Identidade do registro.</param>
/// <param name="ConsultaId">Consulta realizada de origem.</param>
/// <param name="PacienteId">Paciente titular do prontuário.</param>
/// <param name="ProfissionalId">Autor do registro.</param>
/// <param name="Conteudo">Texto livre vigente (já aparado).</param>
/// <param name="CriadoEm">Instante de criação (UTC).</param>
/// <param name="AtualizadoEm">Instante da última edição (UTC).</param>
public sealed record RegistroAtendimentoResponse(
    Guid Id, Guid ConsultaId, Guid PacienteId, Guid ProfissionalId,
    string Conteudo, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm);
