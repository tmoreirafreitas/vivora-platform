namespace Vivora.Application.Clinical.Commands;

/// <summary>
/// Comando de edição do registro de atendimento (HU-012 AC3): quem edita é o sub do JWT da
/// borda — e precisa ser o autor; a consulta é a do caminho, e o conteúdo é o texto livre
/// que substitui o vigente no lugar (sem histórico de versões).
/// </summary>
/// <param name="ProfessionalId">Autor que edita.</param>
/// <param name="AppointmentId">Consulta realizada de origem do registro.</param>
/// <param name="Content">Novo texto livre (aparado no domínio).</param>
public sealed record EditarRegistroAtendimentoCommand(
    Guid ProfessionalId, Guid AppointmentId, string? Content);
