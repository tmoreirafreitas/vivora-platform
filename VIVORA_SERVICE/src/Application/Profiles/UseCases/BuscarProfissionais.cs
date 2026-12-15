using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Errors;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Profiles.UseCases;

/// <summary>
/// Busca pública de profissionais por especialidade (HU-006 AC1/AC2/AC3/AC4): a especialidade
/// é obrigatória — é o ponto de partida da busca — e o refinamento por localidade é um
/// único termo opcional ("cidade ou região", decisão de produto). Só profissionais
/// publicados (aprovados + completos, regra R09) aparecem; quem ainda não foi validado
/// ou está incompleto simplesmente não compõe o resultado. A página é limitada na origem
/// (Premissa V: página ≥ 1, tamanho 1..100, padrão 10); resultado vazio é página vazia
/// com metadados, nunca erro (ADR-0008). O acesso é anônimo por decisão de produto
/// (AC5): a borda não exige sessão e o resumo é o mínimo público do perfil.
/// </summary>
public sealed class BuscarProfissionais(IProfessionalSearchRepository searchRepository)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<ProfissionalEncontradoResumo>>> ExecuteAsync(
        Guid? especialidadeId, string? localidade, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (!especialidadeId.HasValue || especialidadeId.Value == Guid.Empty)
            return Result<PagedList<ProfissionalEncontradoResumo>>.Fail(ProfilesErrors.EspecialidadeObrigatoria);

        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<ProfissionalEncontradoResumo>>.Fail(ProfilesErrors.PaginacaoInvalida);

        // Termo em branco é ausência de refinamento, não busca por espaços.
        var termo = localidade?.Trim();
        var encontrados = await searchRepository.SearchAsync(
            especialidadeId.Value,
            string.IsNullOrEmpty(termo) ? null : termo,
            pagina, tamanhoPagina, cancellationToken);

        var resumo = encontrados
            .Select(encontrado => new ProfissionalEncontradoResumo(
                encontrado.ProfessionalId,
                encontrado.Nome,
                encontrado.Especialidades,
                encontrado.Local))
            .ToList();

        return Result<PagedList<ProfissionalEncontradoResumo>>.Ok(
            new PagedList<ProfissionalEncontradoResumo>(
                resumo,
                encontrados.TotalCount,
                encontrados.PageNumber,
                encontrados.PageSize));
    }
}
