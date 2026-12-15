namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Local único de atendimento como aparece no perfil (HU-004): endereço de exibição
/// (opcional), cidade do refinamento da busca e região complementar (opcional).
/// </summary>
/// <param name="Endereco">Endereço de exibição no perfil público; nulo quando não informado.</param>
/// <param name="Cidade">Cidade do atendimento.</param>
/// <param name="Regiao">Região/localidade complementar; nula quando não informada.</param>
public sealed record LocalAtendimentoResumo(string? Endereco, string Cidade, string? Regiao);
