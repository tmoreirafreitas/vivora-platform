namespace Vivora.Application.Profiles.Commands;

/// <summary>
/// Aprovação de um credenciamento pendente pelo administrador (HU-005 AC2): o profissional
/// analisado e o administrador autor (extraído do access JWT na borda — nunca de parâmetro
/// do pedido, para o registro da análise nascer com o autor real).
/// </summary>
public sealed record AprovarCredenciamentoCommand(Guid ProfessionalId, Guid AdminId);
