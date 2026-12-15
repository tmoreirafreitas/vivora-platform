using Vivora.Application.Kernel;
using Vivora.Domain.Availability;

namespace Vivora.Application.Availability.Repositories;

/// <summary>
/// Persistência das exceções pontuais (DER §2.3): a tela do dono lê as que ainda não
/// encerraram paginadas (Premissa V); a criação confere sobreposição no período; a leitura
/// de horários livres lê só as que cruzam a janela. Remover é excluir a linha — os horários
/// voltam (AC4).
/// </summary>
public interface IAvailabilityExceptionRepository
{
    /// <summary>Exceções que ainda não terminaram (<c>ends_at &gt; agora</c>), do início mais próximo em diante, paginadas na origem.</summary>
    Task<PagedList<AvailabilityException>> ListUpcomingAsync(
        Guid professionalId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>Exceções que cruzam [from, to) — intervalos semiabertos, como a sobreposição do domínio.</summary>
    Task<IReadOnlyList<AvailabilityException>> ListOverlappingAsync(
        Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    Task<AvailabilityException?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task AddAsync(AvailabilityException exception, CancellationToken cancellationToken);

    Task RemoveAsync(AvailabilityException exception, CancellationToken cancellationToken);
}
