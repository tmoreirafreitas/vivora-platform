namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Especialidade do catálogo fixo vinculada ao perfil (HU-004): identidade para a edição,
/// código estável e nome de exibição.
/// </summary>
public sealed record EspecialidadeVinculadaResponse(Guid Id, string Codigo, string Nome);
