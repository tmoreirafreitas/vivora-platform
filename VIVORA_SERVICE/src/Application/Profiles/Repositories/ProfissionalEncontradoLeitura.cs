using Vivora.Application.Profiles.Responses;

namespace Vivora.Application.Profiles.Repositories;

/// <summary>
/// Linha da busca pública já montada na leitura (HU-006): o profissional publicado
/// (identificador, nome de exibição, especialidades que atende e local único) — o mesmo
/// mínimo público do perfil (HU-004), mais o id que o liga à página pública. É o modelo
/// de leitura do repositório de busca; o caso de uso o traduz para a resposta da borda.
/// </summary>
public sealed record ProfissionalEncontradoLeitura(
    Guid ProfessionalId,
    string Nome,
    IReadOnlyList<EspecialidadeVinculadaResumo> Especialidades,
    LocalAtendimentoResumo Local);
