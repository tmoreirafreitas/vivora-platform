namespace Vivora.Domain.Profiles;

/// <summary>
/// Situação do credenciamento do profissional (DER §1.4): coluna text com CHECK de valores —
/// nunca ENUM nativo do Postgres (ADR-0004). <c>pending</c> já permite usar a plataforma; só a
/// publicação na busca fica bloqueada até <c>approved</c> (HU-003 AC4, HU-005, HU-006). A
/// publicação é derivada (view v_published_professional_search), nunca uma flag nesta tabela.
/// </summary>
public static class CredentialingStatus
{
    public const string Pending = "pending";

    public const string Approved = "approved";

    public const string Rejected = "rejected";
}
