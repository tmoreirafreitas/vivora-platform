using Vivora.Application.Profiles.Policies;
using Vivora.Domain.Profiles;

namespace Vivora.UnitTests;

/// <summary>
/// Regra R09 / HU-004 AC3 / AC5 — publicação derivada do perfil: aprovado + local +
/// ao menos uma especialidade. Sem flag persistida: esta política é a única definição,
/// consumida pela visão pública, pelo "meu perfil" e futuramente pela busca (HU-006).
/// </summary>
public sealed class ProfilePublicationPolicyTests
{
    [Fact]
    public void Deve_ConsiderarPublicado_QuandoAprovadoComLocalEEspecialidade()
    {
        Assert.True(ProfilePublicationPolicy.IsPublished(
            CredentialingStatus.Approved, hasLocation: true, specialtyCount: 2));
    }

    [Fact]
    public void Deve_NaoConsiderarPublicado_QuandoPendenteMesmoCompleto()
    {
        Assert.False(ProfilePublicationPolicy.IsPublished(
            CredentialingStatus.Pending, hasLocation: true, specialtyCount: 2));
    }

    [Fact]
    public void Deve_NaoConsiderarPublicado_QuandoRejeitadoMesmoCompleto()
    {
        Assert.False(ProfilePublicationPolicy.IsPublished(
            CredentialingStatus.Rejected, hasLocation: true, specialtyCount: 2));
    }

    [Fact]
    public void Deve_NaoConsiderarPublicado_QuandoAprovadoSemLocal()
    {
        Assert.False(ProfilePublicationPolicy.IsPublished(
            CredentialingStatus.Approved, hasLocation: false, specialtyCount: 2));
    }

    [Fact]
    public void Deve_NaoConsiderarPublicado_QuandoAprovadoSemEspecialidade()
    {
        Assert.False(ProfilePublicationPolicy.IsPublished(
            CredentialingStatus.Approved, hasLocation: true, specialtyCount: 0));
    }

    [Fact]
    public void Deve_ConsiderarCompleto_QuandoTemLocalEEspecialidade()
    {
        Assert.True(ProfilePublicationPolicy.IsComplete(hasLocation: true, specialtyCount: 1));
    }

    [Fact]
    public void Deve_NaoConsiderarCompleto_QuandoFaltaLocalOuEspecialidade()
    {
        Assert.False(ProfilePublicationPolicy.IsComplete(hasLocation: false, specialtyCount: 1));
        Assert.False(ProfilePublicationPolicy.IsComplete(hasLocation: true, specialtyCount: 0));
    }
}
