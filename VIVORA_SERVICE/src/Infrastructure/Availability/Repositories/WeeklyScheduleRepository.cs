using Microsoft.EntityFrameworkCore;
using Vivora.Application.Availability.Repositories;
using Vivora.Domain.Availability;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Availability.Repositories;

/// <summary>
/// Persistência de weekly_schedules (DER §2.2): a lista sai ordenada por dia e relógio —
/// a ordem determinística da leitura do dono e da expansão na calculadora.
/// </summary>
internal sealed class WeeklyScheduleRepository(VivoraDbContext context) : IWeeklyScheduleRepository
{
    public async Task<IReadOnlyList<WeeklySchedule>> ListByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken) =>
        await context.Set<WeeklySchedule>()
            .Where(w => w.ProfessionalId == professionalId)
            .OrderBy(w => w.Weekday)
            .ThenBy(w => w.StartTime)
            .ToListAsync(cancellationToken);

    public Task AddRangeAsync(IReadOnlyCollection<WeeklySchedule> ranges, CancellationToken cancellationToken) =>
        context.Set<WeeklySchedule>().AddRangeAsync(ranges, cancellationToken);

    public void RemoveRange(IReadOnlyCollection<WeeklySchedule> ranges) =>
        context.Set<WeeklySchedule>().RemoveRange(ranges);
}
