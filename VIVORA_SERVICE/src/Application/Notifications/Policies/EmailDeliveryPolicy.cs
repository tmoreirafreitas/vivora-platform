namespace Vivora.Application.Notifications.Policies;

/// <summary>
/// Política do canal de e-mail (ADR-0009 item 4 — retentativa e backoff LIMITADOS).
/// Parâmetros do kickoff (aprováveis por quem implementa): teto de tentativas e escada de
/// backoff em minutos; a escada repete o último degrau enquanto durarem as tentativas.
/// Valores validados fail-fast na composição (padrão SEG-A03).
/// </summary>
public sealed class EmailDeliveryPolicy
{
    public const int TetoTentativasMaximo = 10;

    public EmailDeliveryPolicy(int maxAttempts, IReadOnlyList<TimeSpan> backoffDelays)
    {
        if (maxAttempts is < 1 or > TetoTentativasMaximo)
            throw new InvalidOperationException(
                $"Email:MaxAttempts deve estar entre 1 e {TetoTentativasMaximo}.");
        if (backoffDelays is null || backoffDelays.Count == 0 || backoffDelays.Any(d => d <= TimeSpan.Zero))
            throw new InvalidOperationException("Email:BackoffMinutes deve ser uma lista de durações positivas.");

        MaxAttempts = maxAttempts;
        BackoffDelays = backoffDelays;
    }

    public int MaxAttempts { get; }

    public IReadOnlyList<TimeSpan> BackoffDelays { get; }

    /// <summary>Espera até a próxima tentativa dado o número de tentativas já falhadas.</summary>
    public TimeSpan NextDelay(int failedAttempts)
    {
        if (failedAttempts < 1)
            throw new InvalidOperationException("Não há espera sem tentativa falhada anterior.");

        var degrau = Math.Min(failedAttempts, BackoffDelays.Count) - 1;
        return BackoffDelays[degrau];
    }

    /// <summary>Depois desta tentativa falhada, a notificação fecha em `failed`.</summary>
    public bool IsPermanentlyFailed(int attempts) => attempts >= MaxAttempts;
}
