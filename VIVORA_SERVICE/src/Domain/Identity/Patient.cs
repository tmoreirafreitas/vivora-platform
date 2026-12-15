using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Tabela-âncora do papel paciente (DER §1.2): 1:1 com users por construção — a PK é a FK
/// (fk_patients_users, ON DELETE RESTRICT). Existe para tipar as FKs do domínio: uma consulta
/// nunca aponta para um administrador ou outro profissional. O id é o do user, não é gerado aqui.
/// </summary>
public sealed class Patient
{
    /// <summary>Mesmo id do user correspondente (PK compartilhada — 1:1 por construção).</summary>
    public Guid Id { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private Patient()
    {
    }

    /// <summary>Fábrica da âncora: exige a identidade da conta correspondente.</summary>
    public static Patient Create(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new InvariantViolationException("A âncora de paciente precisa da identidade da conta.");

        return new Patient { Id = userId };
    }
}
