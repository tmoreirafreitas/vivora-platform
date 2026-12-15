namespace Vivora.Application.Identity.Security;

/// <summary>
/// Papéis declarados pelas tabelas-âncora (decisão M4): o papel NÃO é coluna de users —
/// existe porque a âncora tipa as FKs do domínio. O papel do administrador nasce pelo seed
/// operacional na subida (ADR-0007 D7, HU-005) — não há cadastro público de admin.
/// </summary>
public static class IdentityRoles
{
    /// <summary>Papel do paciente (âncora patients — DER §1.2).</summary>
    public const string Paciente = "paciente";

    /// <summary>Papel do profissional de saúde (âncora professionals — DER §1.2, HU-003).</summary>
    public const string Profissional = "profissional";

    /// <summary>Papel do administrador do VIVORA (âncora admins — DER §1.2, HU-005).</summary>
    public const string Admin = "admin";
}
