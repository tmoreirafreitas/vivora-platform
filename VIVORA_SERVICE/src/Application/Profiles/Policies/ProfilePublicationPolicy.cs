using Vivora.Domain.Profiles;

namespace Vivora.Application.Profiles.Policies;

/// <summary>
/// Publicação derivada do perfil do profissional (regra R09; HU-004 AC3/AC5): o perfil
/// aparece para pacientes somente quando o credenciamento está <c>approved</c> E o perfil
/// está completo (local único cadastrado + ao menos uma especialidade). Não há flag
/// persistida — esta política é a definição única, consumida pela visão pública, pelo
/// "meu perfil" do dono e, futuramente, pela busca (HU-006).
/// </summary>
public static class ProfilePublicationPolicy
{
    /// <summary>Perfil completo: local de atendimento cadastrado e ao menos uma especialidade.</summary>
    public static bool IsComplete(bool hasLocation, int specialtyCount) =>
        hasLocation && specialtyCount >= 1;

    /// <summary>Publicado: credenciamento aprovado com o perfil completo.</summary>
    public static bool IsPublished(string credentialingStatus, bool hasLocation, int specialtyCount) =>
        credentialingStatus == CredentialingStatus.Approved &&
        IsComplete(hasLocation, specialtyCount);
}
