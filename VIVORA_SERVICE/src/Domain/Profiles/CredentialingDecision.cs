namespace Vivora.Domain.Profiles;

/// <summary>
/// Decisão registrada numa análise de credenciamento (DER §1.8): coluna text com CHECK de
/// valores — nunca ENUM nativo do Postgres (ADR-0004). Os literais coincidem com os status
/// terminais do credenciamento porque a decisão é o que move o status, mas são conceitos
/// distintos: a decisão é o ato do administrador (histórico append-only); o status é a
/// situação vigente do cadastro.
/// </summary>
public static class CredentialingDecision
{
    public const string Approved = "approved";

    public const string Rejected = "rejected";
}
