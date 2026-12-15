namespace Vivora.Api.Profiles.Responses;

/// <summary>
/// Perfil editável do profissional autenticado para a borda (HU-004): nome, situação do
/// credenciamento, especialidades vinculadas, local único quando configurado e os
/// derivados completo/publicado — a área do profissional orienta a configuração a partir
/// daqui, sem conhecer a política de publicação.
/// </summary>
public sealed record MeuPerfilResponse(
    string Nome,
    string StatusCredenciamento,
    bool PerfilCompleto,
    bool Publicado,
    IReadOnlyList<EspecialidadeVinculadaResponse> Especialidades,
    LocalAtendimentoResponse? Local);
