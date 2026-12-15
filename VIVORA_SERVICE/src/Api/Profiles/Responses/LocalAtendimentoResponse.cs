namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Local único de atendimento do perfil público/editável (HU-004): endereço de exibição,
/// cidade do refinamento da busca e região complementar — os opcionais vêm nulos quando
/// não informados.
/// </summary>
public sealed record LocalAtendimentoResponse(string? Endereco, string Cidade, string? Regiao);
