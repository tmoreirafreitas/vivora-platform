using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Token de atualização de acesso (DER §1.9) — só o hash é persistido (ADR-0007); o valor do
/// token nunca vai para log (Premissa VI). Rotativo: <see cref="ReplacedById"/> forma a cadeia
/// que permite revogar a família inteira quando um token revogado é reapresentado. A janela
/// (expires_at &gt; issued_at) é CHECK no banco (ck_refresh_tokens_window) e invariante aqui.
/// O ciclo de vida é da entidade: nasce ativo pela fábrica, <see cref="RotateTo"/> o aposenta
/// apontando para o substituto e <see cref="RevokeAt"/> o encerra — as condições previsíveis
/// (revogado, expirado) são consultadas em <see cref="IsRevoked"/>/<see cref="IsExpiredAt"/>
/// e viram <c>Result</c> no caso de uso; chegar à transição com elas violadas é erro de
/// programação e sai como invariante violada.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset IssuedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Revogação explícita (logout, reuso suspeito) — nula enquanto o token está ativo.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Token que substituiu este na rotação — nulo enquanto não houver rotação.</summary>
    public Guid? ReplacedById { get; private set; }

    /// <summary>True quando a revogação explícita já encerrou a sessão (logout, rotação, cascata).</summary>
    public bool IsRevoked => RevokedAt is not null;

    // EF Core materializa pelo construtor parameterless.
    private RefreshToken()
    {
    }

    /// <summary>
    /// Fábrica do token ativo: exige identidades, hash não vazio e janela real
    /// (expiração posterior à emissão) — o mesmo invariante do CHECK do banco.
    /// </summary>
    public static RefreshToken Create(
        Guid id, Guid userId, string tokenHash, DateTimeOffset issuedAt, DateTimeOffset expiresAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O refresh token precisa de identidade não vazia.");

        if (userId == Guid.Empty)
            throw new InvariantViolationException("O refresh token precisa da conta dona.");

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new InvariantViolationException("O refresh token precisa do hash não vazio.");

        if (expiresAt <= issuedAt)
            throw new InvariantViolationException("A janela do refresh token precisa fechar depois de abrir.");

        return new RefreshToken
        {
            Id = id,
            UserId = userId,
            TokenHash = tokenHash,
            IssuedAt = issuedAt,
            ExpiresAt = expiresAt,
        };
    }

    /// <summary>True quando o instante cai no fim ou além da janela — condição de tempo, não de estado.</summary>
    public bool IsExpiredAt(DateTimeOffset instant) => ExpiresAt <= instant;

    /// <summary>
    /// Encerra a sessão no instante dado. Idempotente: a primeira revogação vale (a cascata
    /// de reuso e o logout caminham pela cadeia sem distinguir quem revogou primeiro).
    /// </summary>
    public void RevokeAt(DateTimeOffset revokedAt) => RevokedAt ??= revokedAt;

    /// <summary>
    /// Rotação (SEG-A06): aposenta este elo apontando para o substituto da mesma conta.
    /// Rotacionar token revogado ou expirado — ou para substituto alheio — é erro de
    /// programação: o caso de uso consulta <see cref="IsRevoked"/>/<see cref="IsExpiredAt"/>
    /// antes e responde as condições previsíveis como <c>Result</c>.
    /// </summary>
    public void RotateTo(RefreshToken substitute, DateTimeOffset rotatedAt)
    {
        if (substitute is null || substitute.Id == Guid.Empty || substitute.Id == Id)
            throw new InvariantViolationException("A rotação precisa de um substituto distinto e identificado.");

        if (substitute.UserId != UserId)
            throw new InvariantViolationException("O substituto da rotação precisa ser da mesma conta.");

        if (RevokedAt is not null)
            throw new InvariantViolationException("Token já revogado não pode ser rotacionado.");

        if (ExpiresAt <= rotatedAt)
            throw new InvariantViolationException("Token expirado não pode ser rotacionado.");

        RevokedAt = rotatedAt;
        ReplacedById = substitute.Id;
    }
}
