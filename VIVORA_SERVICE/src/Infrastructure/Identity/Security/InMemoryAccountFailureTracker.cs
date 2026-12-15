using System.Collections.Concurrent;
using Vivora.Application.Identity.Security;

namespace Vivora.Infrastructure.Identity.Security;

/// <summary>
/// Contagem de falhas de credencial por conta (SEG-A12) em memória do processo: janela
/// móvel com máximos configuráveis (Auth:LoginThrottle:MaxFailures=5 / WindowMinutes=15 —
/// parâmetros do kickoff, fail-fast na composição). O estado é do pod que atende — a
/// estratégia aceita isso no ambiente atual (sem Redis); reinício reabre o portão, o
/// limitador de IP da borda continua cobrindo a força bruta. Cada falha guarda o instante;
/// o bloqueio pede para esperar até a falha mais antiga da janela sair dela.
/// </summary>
internal sealed class InMemoryAccountFailureTracker(
    TimeProvider timeProvider,
    int maxFailures,
    TimeSpan window) : IAccountFailureTracker
{
    private readonly ConcurrentDictionary<string, ConcurrentQueue<DateTimeOffset>> _falhasPorConta = new();

    public int? BlockedRetryAfterSeconds(string normalizedEmail)
    {
        if (!TryGetFalhas(normalizedEmail, out var falhas))
            return null;

        var agora = timeProvider.GetUtcNow();
        PodaJanela(falhas, agora);

        if (falhas.Count < maxFailures)
            return null;

        // A fila está ordenada no tempo: a mais antiga define quando o limite desce.
        if (!falhas.TryPeek(out var maisAntiga))
            return null;

        var espera = maisAntiga + window - agora;
        return espera > TimeSpan.Zero ? (int)Math.Ceiling(espera.TotalSeconds) : null;
    }

    public void RecordFailure(string normalizedEmail)
    {
        var falhas = _falhasPorConta.GetOrAdd(normalizedEmail, _ => new ConcurrentQueue<DateTimeOffset>());
        var agora = timeProvider.GetUtcNow();
        PodaJanela(falhas, agora);
        falhas.Enqueue(agora);
    }

    public void Reset(string normalizedEmail) =>
        _falhasPorConta.TryRemove(normalizedEmail, out _);

    private bool TryGetFalhas(string email, out ConcurrentQueue<DateTimeOffset> falhas) =>
        _falhasPorConta.TryGetValue(email, out falhas!);

    private void PodaJanela(ConcurrentQueue<DateTimeOffset> falhas, DateTimeOffset agora)
    {
        while (falhas.TryPeek(out var antiga) && antiga + window <= agora)
            falhas.TryDequeue(out _);
    }
}
