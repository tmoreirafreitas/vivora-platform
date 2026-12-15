using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Token de redefinição de senha (DER §1.10) — uso único (HU-002 AC5): ao consumir, marca-se
/// <see cref="UsedAt"/>; token com UsedAt definido não é aceito de novo. Só o hash é persistido;
/// a janela (expires_at &gt; created_at) é CHECK no banco (ck_password_reset_tokens_window) e
/// invariante aqui. O índice parcial ix_password_reset_tokens_open serve a busca do token
/// ainda não consumido. Disponibilidade é consulta da entidade (<see cref="IsAvailableAt"/>);
/// as transições são <see cref="ConsumeAt"/> (uso bem-sucedido, estrito) e
/// <see cref="InvalidateAt"/> (morte por nova solicitação, idempotente).
/// </summary>
public sealed class PasswordResetToken
{
    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Instante do consumo (ou da invalidação por supersessão) — nulo enquanto o token estiver aberto.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private PasswordResetToken()
    {
    }

    /// <summary>
    /// Fábrica do token aberto: exige identidades, hash não vazio e janela real
    /// (expiração posterior à criação) — o mesmo invariante do CHECK do banco.
    /// </summary>
    public static PasswordResetToken Create(
        Guid id, Guid userId, string tokenHash, DateTimeOffset createdAt, DateTimeOffset expiresAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O token de recuperação precisa de identidade não vazia.");

        if (userId == Guid.Empty)
            throw new InvariantViolationException("O token de recuperação precisa da conta dona.");

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new InvariantViolationException("O token de recuperação precisa do hash não vazio.");

        if (expiresAt <= createdAt)
            throw new InvariantViolationException("A janela do token de recuperação precisa fechar depois de abrir.");

        return new PasswordResetToken
        {
            Id = id,
            UserId = userId,
            TokenHash = tokenHash,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
        };
    }

    /// <summary>True quando o token segue aberto e dentro da janela no instante dado.</summary>
    public bool IsAvailableAt(DateTimeOffset instant) => UsedAt is null && ExpiresAt > instant;

    /// <summary>
    /// Uso bem-sucedido: consome o uso único. Consumir token já consumido ou expirado é erro
    /// de programação — o caso de uso consulta <see cref="IsAvailableAt"/> antes e responde a
    /// condição previsível (o erro genérico anti-sondagem) como <c>Result</c>.
    /// </summary>
    public void ConsumeAt(DateTimeOffset consumedAt)
    {
        if (UsedAt is not null)
            throw new InvariantViolationException("Token de recuperação já consumido não pode ser consumido de novo.");

        if (ExpiresAt <= consumedAt)
            throw new InvariantViolationException("Token de recuperação expirado não pode ser consumido.");

        UsedAt = consumedAt;
    }

    /// <summary>
    /// Morte por supersessão: uma nova solicitação invalida as anteriores (AC5). Idempotente
    /// — o primeiro instante vale, e token já vencido também se invalida (a busca por abertos
    /// não filtra a janela).
    /// </summary>
    public void InvalidateAt(DateTimeOffset invalidatedAt) => UsedAt ??= invalidatedAt;
}
