namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Credenciamento atual do profissional autenticado para a borda (AC4 / HU-003): status para
/// o aviso "pendente de validação", conselho/registro declarados e o envio vigente. Dado do
/// próprio dono apenas — a rota não aceita identificador de recurso. HU-005: quando rejeitado,
/// o motivo da rejeição viaja junto para o profissional corrigir e reenviar; nos demais
/// status é nulo.
/// </summary>
public sealed record CredenciamentoAtualResponse(
    string StatusCredenciamento,
    string NomeConselho,
    string RegistroConselho,
    DateTimeOffset EnviadoEm,
    string? MotivoRejeicao);
