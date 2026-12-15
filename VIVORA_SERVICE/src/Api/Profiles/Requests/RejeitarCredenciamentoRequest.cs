namespace Vivora.Api.Profiles.Requests;

/// <summary>
/// Pedido de rejeição de credenciamento pelo administrador (HU-005 AC3): só o motivo — é a
/// comunicação ao profissional do que corrigir para reenviar. Obrigatório, aparado e com
/// teto de tamanho na validação da borda; o CHECK do banco é a rede de segurança.
/// </summary>
/// <param name="Motivo">Motivo da rejeição (não vazio, até 500 caracteres).</param>
public sealed record RejeitarCredenciamentoRequest(string? Motivo);
