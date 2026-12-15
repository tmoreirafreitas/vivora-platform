namespace Vivora.Application.Profiles.Commands;

/// <summary>
/// Rejeição de um credenciamento pendente pelo administrador (HU-005 AC3): o profissional
/// analisado, o administrador autor (extraído do access JWT na borda) e o motivo que será
/// exibido ao profissional para ele corrigir os dados e reenviar — obrigatório e aparado
/// pela validação da borda e pela fábrica da análise.
/// </summary>
public sealed record RejeitarCredenciamentoCommand(Guid ProfessionalId, Guid AdminId, string Motivo);
