using Vivora.Application.Kernel;
using Microsoft.EntityFrameworkCore;

namespace Vivora.Infrastructure.Persistence;

/// <summary>
/// Paginação única da persistência (Premissa V):
/// valida página e tamanho (1..100), rejeita a página cujo Skip transbordaria o
/// `int` e busca uma linha além da página para saber se há próxima. O COUNT exato
/// só é consultado quando há próxima página; sem ela, o total é aritmético
/// (skip + linhas retornadas) — uma query a menos no caso comum (fila vazia ou
/// menor que a página). A consulta chega filtrada e ordenada pelo repositório,
/// que é quem conhece a intenção de negócio.
/// </summary>
internal static class PagedQueryExtensions
{
    private const int TamanhoMaximoPagina = 100;

    public static async Task<PagedList<T>> ToPagedListAsync<T>(
        this IQueryable<T> query, int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageNumber);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, TamanhoMaximoPagina);
        // (pageNumber - 1) * pageSize tem de caber no int aceito pelo Skip. A conta vai em
        // long: com pageSize 1, int.MaxValue / 1 + 1 transbordaria o próprio int e o guarda
        // rejeitaria qualquer página válida.
        if ((long)pageNumber > (long)int.MaxValue / pageSize + 1)
            throw new ArgumentOutOfRangeException(
                nameof(pageNumber), pageNumber,
                "A página é grande demais para o tamanho de página informado.");

        var skip = (pageNumber - 1) * pageSize;
        var fetched = await query.Skip(skip).Take(pageSize + 1).ToListAsync(cancellationToken);
        if (fetched.Count <= pageSize)
            return new PagedList<T>(fetched, skip + fetched.Count, pageNumber, pageSize);

        var count = await query.CountAsync(cancellationToken);
        return new PagedList<T>(fetched.Take(pageSize).ToList(), count, pageNumber, pageSize);
    }
}
