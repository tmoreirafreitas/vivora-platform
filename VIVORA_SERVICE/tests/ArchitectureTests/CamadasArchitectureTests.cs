namespace Vivora.ArchitectureTests;

/// <summary>
/// Regras de camada do ADR-0001 (R3/R4) e da constituição (Premissas III e IV [B]),
/// bloqueando violações desde a fundação: dependências somente no sentido
/// Api → Application → Domain, com Infrastructure como adaptador registrado
/// apenas no composition root (Program.cs, namespace global).
/// EF Core/Npgsql/ASP.NET Core confinados a Infrastructure e Api (regra R3).
/// </summary>
public sealed class CamadasArchitectureTests
{
    [Fact]
    public void Deve_NaoDependerDeCamadasSuperioresNiDeFramework_De_Persistencia_QuandoTipoEstiverEmDomain()
    {
        var forbidden = new[] { "Vivora.Application", "Vivora.Infrastructure", "Vivora.Api" }
            .Concat(ProductionArchitecture.ForbiddenFrameworkReferences())
            .ToArray();

        ProductionArchitecture.AssertNoDependencyFrom("Vivora.Domain", forbidden);
    }

    [Fact]
    public void Deve_NaoDependerDeInfrastructureOuApiNiDeFramework_De_Persistencia_QuandoTipoEstiverEmApplication()
    {
        var forbidden = new[] { "Vivora.Infrastructure", "Vivora.Api" }
            .Concat(ProductionArchitecture.ForbiddenFrameworkReferences())
            .ToArray();

        ProductionArchitecture.AssertNoDependencyFrom("Vivora.Application", forbidden);
    }

    [Fact]
    public void Deve_NaoDependerDeApi_QuandoTipoEstiverEmInfrastructure()
    {
        ProductionArchitecture.AssertNoDependencyFrom("Vivora.Infrastructure", ["Vivora.Api"]);
    }

    [Fact]
    public void Deve_NaoAcessarInfrastructure_QuandoTipoEstiverNaApiForaDoCompositionRoot()
    {
        // Program.cs (namespace global) é o único ponto de contato Api → Infrastructure
        // (registro de implementações, ADR-0002); o restante da Api fala com o núcleo
        // apenas pelos contratos de Application.
        ProductionArchitecture.AssertNoDependencyFrom("Vivora.Api", ["Vivora.Infrastructure"]);
    }
}
