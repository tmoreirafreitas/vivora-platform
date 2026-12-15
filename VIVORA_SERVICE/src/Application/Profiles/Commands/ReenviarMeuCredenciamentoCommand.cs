namespace Vivora.Application.Profiles.Commands;

/// <summary>
/// Reenvio do próprio credenciamento rejeitado (HU-005 AC4): o dono (sempre o sub do access
/// JWT na borda) e o conselho/registro corrigidos — o que o administrador lê na nova análise
/// é o dado declarado corrigido, não o que foi rejeitado.
/// </summary>
public sealed record ReenviarMeuCredenciamentoCommand(
    Guid ProfessionalId, string NomeConselho, string RegistroConselho);
