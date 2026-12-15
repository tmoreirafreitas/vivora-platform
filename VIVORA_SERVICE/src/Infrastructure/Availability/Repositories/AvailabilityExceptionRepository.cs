using Microsoft.EntityFrameworkCore;
using Vivora.Application.Availability.Repositories;
using Vivora.Application.Kernel;
using Vivora.Domain.Availability;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Availability.Repositories;

/// <summary>
/// Persistência de availability_exceptions (DER §2.3): leituras sempre limitadas ao
/// profissional e ao período (janela de tela ou janela de cálculo) — a listagem do dono é
/// paginada na origem (Premissa V), nunca volume sem limite.
/// </summary>
internal sealed class AvailabilityExceptionRepository(VivoraDbContext context) : IAvailabilityExceptionRepository
{
    public Task<PagedList<AvailabilityException>> ListUpcomingAsync(
        Guid professionalId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken) =>
        context.Set<AvailabilityException>()
            .Where(e => e.ProfessionalId == professionalId && e.EndsAt > now)
            .OrderBy(e => e.StartsAt)
            .ToPagedListAsync(pagina, tamanhoPagina, cancellationToken);

    public async Task<IReadOnlyList<AvailabilityException>> ListOverlappingAsync(
        Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        await context.Set<AvailabilityException>()
            .Where(e => e.ProfessionalId == professionalId && e.StartsAt < to && e.EndsAt > from)
            .OrderBy(e => e.StartsAt)
            .ToListAsync(cancellationToken);

    public Task<AvailabilityException?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<AvailabilityException>()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task AddAsync(AvailabilityException exception, CancellationToken cancellationToken) =>
        context.Set<AvailabilityException>().AddAsync(exception, cancellationToken).AsTask();

    public Task RemoveAsync(AvailabilityException exception, CancellationToken cancellationToken)
    {
        context.Set<AvailabilityException>().Remove(exception);
        return Task.CompletedTask;
    }
}
