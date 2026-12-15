namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Visão pública do profissional para a borda (HU-004 AC2): nome, especialidades e local —
/// somente publicado (aprovado + completo) é servido; qualquer outro estado sai como o
/// mesmo 404 do perfil inexistente.
/// </summary>
public sealed record PerfilPublicoResponse(
    string Nome,
    IReadOnlyList<EspecialidadeVinculadaResponse> Especialidades,
    LocalAtendimentoResponse Local);
