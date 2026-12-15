using Vivora.Domain.Kernel;

namespace Vivora.Domain.Identity;

/// <summary>
/// Tabela-âncora do papel profissional (DER §1.2): 1:1 com users por construção — a PK é a FK
/// (fk_professionals_users, ON DELETE RESTRICT). Existe para tipar as FKs do domínio: uma
/// consulta nunca aponta para um paciente ou administrador. O id é o do user, não é gerado aqui.
/// O timezone IANA é dado de domínio (ADR-0006, D9): default America/Sao_Paulo, validado na
/// criação — o Postgres não valida nomes de fuso.
/// </summary>
public sealed class Professional
{
    /// <summary>Fuso IANA padrão do produto (DER §1.2 / ADR-0006 D9).</summary>
    public const string DefaultTimezone = "America/Sao_Paulo";

    /// <summary>Mesmo id do user correspondente (PK compartilhada — 1:1 por construção).</summary>
    public Guid Id { get; private set; }

    public string Timezone { get; private set; } = DefaultTimezone;

    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private Professional()
    {
    }

    /// <summary>
    /// Fábrica da âncora: exige a identidade da conta e um timezone não vazio (o padrão do
    /// produto quando omitido).
    /// </summary>
    public static Professional Create(Guid userId, string timezone = DefaultTimezone)
    {
        if (userId == Guid.Empty)
            throw new InvariantViolationException("A âncora de profissional precisa da identidade da conta.");

        if (string.IsNullOrWhiteSpace(timezone))
            throw new InvariantViolationException("O profissional precisa de um timezone IANA não vazio.");

        return new Professional { Id = userId, Timezone = timezone };
    }
}
