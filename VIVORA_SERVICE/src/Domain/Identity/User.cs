using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Conta de acesso (DER §1.1) — raiz compartilhada dos três papéis: o papel é declarado pela
/// tabela-âncora (patients, professionals, admins), nunca por coluna role (decisão M4).
/// O e-mail é único por construção no banco (ux_users_email) e case-sensitive: a fábrica
/// normaliza em minúsculo antes de gravar. O hash é BCrypt (ADR-0007): nunca em claro, nunca
/// em log; o CHECK do banco (length &gt;= 60) é a rede de segurança contra seed mal formado.
/// As invariantes vivem aqui (Premissa III): nascimento só por <see cref="Create"/> e troca
/// de hash só por <see cref="ChangePasswordHash"/> — chamador nenhum escreve propriedade.
/// </summary>
public sealed class User
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless; o backing é o estado persistido.
    private User()
    {
    }

    /// <summary>
    /// Fábrica da conta: valida identidade, e-mail (normalizado: trim + minúsculas), hash e
    /// nome. Argumento inválido é erro de programação — a borda já validou formato — e sai
    /// como violação de invariante (base b do ADR-0008), nunca como regra previsível.
    /// </summary>
    public static User Create(Guid id, string email, string passwordHash, string fullName)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A conta precisa de identidade não vazia.");

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new InvariantViolationException("A conta precisa de hash de senha não vazio.");

        if (string.IsNullOrWhiteSpace(fullName))
            throw new InvariantViolationException("A conta precisa de nome não vazio.");

        var normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedEmail.Length == 0)
            throw new InvariantViolationException("A conta precisa de e-mail não vazio.");

        return new User
        {
            Id = id,
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            FullName = fullName,
        };
    }

    /// <summary>
    /// Troca o hash da senha (upgrade de custo no login e redefinição concluída): a nova
    /// senha já chega hasheada pela porta de segurança — aqui só se protege a invariante
    /// de nunca gravar hash vazio sobre uma conta viva.
    /// </summary>
    public void ChangePasswordHash(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            throw new InvariantViolationException("O novo hash de senha não pode ser vazio.");

        PasswordHash = newPasswordHash;
    }
}
