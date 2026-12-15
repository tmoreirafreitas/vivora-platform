namespace Vivora.Application.Profiles.Responses;

/// <summary>
/// Especialidade do catálogo fixo já vinculada ao perfil do profissional (HU-004):
/// identidade para a edição, código estável e nome de exibição.
/// </summary>
/// <param name="Id">Identificador da especialidade no catálogo.</param>
/// <param name="Codigo">Código estável do catálogo (chave do seed).</param>
/// <param name="Nome">Nome exibido ao paciente.</param>
public sealed record EspecialidadeVinculadaResumo(Guid Id, string Codigo, string Nome);
