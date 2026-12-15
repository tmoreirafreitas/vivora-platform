namespace Vivora.Api.Profiles.Requests;

/// <summary>
/// Pedido de reenvio do credenciamento rejeitado (HU-005 AC4): o conselho e o registro
/// corrigidos pelo profissional a partir do motivo da rejeição. A validação de formato é
/// FluentValidation na borda (ADR-0008 regra 4), com a mesma régua de não vazio do cadastro.
/// </summary>
/// <param name="NomeConselho">Nome corrigido do conselho (não vazio, nem apenas espaços).</param>
/// <param name="RegistroConselho">Registro corrigido no conselho (não vazio, nem apenas espaços).</param>
public sealed record ReenviarCredenciamentoRequest(string? NomeConselho, string? RegistroConselho);
