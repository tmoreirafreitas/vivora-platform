using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Tabela-âncora do papel administrador (DER §1.2): 1:1 com users por construção — a PK é a FK
/// (fk_admins_users, ON DELETE RESTRICT). Existe para tipar as FKs do domínio — a FK de
/// credentialing_reviews.reviewer_admin_id só aceita quem tem esta âncora. O id é o do user,
/// não é gerado aqui. Conta de administrador nasce só por seed operacional (ADR-0007 D7):
/// não há cadastro público de admin.
/// </summary>
public sealed class Admin
{
    /// <summary>Mesmo id do user correspondente (PK compartilhada — 1:1 por construção).</summary>
    public Guid Id { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private Admin()
    {
    }

    /// <summary>Fábrica da âncora: exige a identidade da conta correspondente.</summary>
    public static Admin Create(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new InvariantViolationException("A âncora de administrador precisa da identidade da conta.");

        return new Admin { Id = userId };
    }
}
