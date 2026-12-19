using Vivora.Domain.Availability;

namespace Vivora.Application.Availability.Repositories;

/// <summary>
/// Persistência das faixas da grade semanal (DER §2.2): a lista vem ordenada por dia e
/// relógio (a ordem da leitura e da expansão); salvar a grade substitui o conjunto —
/// remove as faixas atuais e grava as novas na mesma transação do caso de uso.
/// </summary>
public interface IWeeklyScheduleRepository
{
    Task<IReadOnlyList<WeeklySchedule>> ListByProfessionalIdAsync(
        Guid professionalId, CancellationToken cancellationToken);

    /// <summary>Grava o conjunto de faixas numa só operação, na transação corrente.</summary>
    Task AddRangeAsync(IReadOnlyCollection<WeeklySchedule> ranges, CancellationToken cancellationToken);

    /// <summary>Remove o conjunto de faixas numa só operação, na transação corrente.</summary>
    void RemoveRange(IReadOnlyCollection<WeeklySchedule> ranges);
}
