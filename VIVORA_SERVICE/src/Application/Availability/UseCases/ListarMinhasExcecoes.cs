using Vivora.Application.Availability.Errors;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;

namespace Vivora.Application.Availability.UseCases;

/// <summary>
/// Os bloqueios pontuais futuros do próprio profissional, paginados (HU-007 AC2/AC4,
/// Premissa V): só os que ainda não terminaram, do início mais próximo em diante, com
/// metadados de navegação. O dono vem sempre do sub do JWT; vale em qualquer situação do
/// credenciamento, como a configuração da grade.
/// </summary>
public sealed class ListarMinhasExcecoes(
    IAvailabilityExceptionRepository exceptionRepository,
    TimeProvider timeProvider)
{
    /// <summary>Tamanho padrão da Premissa V quando a borda não informa.</summary>
    public const int DefaultPageSize = 10;

    /// <summary>Teto da Premissa V: nenhum volume sem limite explícito.</summary>
    public const int MaxPageSize = 100;

    public async Task<Result<PagedList<ExcecaoResumo>>> ExecuteAsync(
        Guid professionalId, int pagina, int tamanhoPagina, CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanhoPagina < 1 || tamanhoPagina > MaxPageSize)
            return Result<PagedList<ExcecaoResumo>>.Fail(AvailabilityErrors.PaginacaoInvalida);

        var excecoes = await exceptionRepository.ListUpcomingAsync(
            professionalId, timeProvider.GetUtcNow(), pagina, tamanhoPagina, cancellationToken);

        return Result<PagedList<ExcecaoResumo>>.Ok(new PagedList<ExcecaoResumo>(
            excecoes.Select(ObterMinhaDisponibilidade.ParaResumo).ToList(),
            excecoes.TotalCount,
            excecoes.PageNumber,
            excecoes.PageSize));
    }
}
