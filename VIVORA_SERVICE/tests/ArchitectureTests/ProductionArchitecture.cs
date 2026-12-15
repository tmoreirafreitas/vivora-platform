using ArchUnitNET.Domain;
using ArchUnitNET.Loader;

using Vivora.Api.Health.Responses;
namespace Vivora.ArchitectureTests;

/// <summary>
/// Carga única das quatro assemblies de produção para as regras de arquitetura
/// (ADR-0011: capacidade de teste de arquitetura; referência ArchUnitNET).
/// A análise varre os tipos e suas dependências reais (corpo de métodos incluído),
/// então as regras pegam tanto import no topo quanto uso pontual.
/// </summary>
internal static class ProductionArchitecture
{
    public static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            System.Reflection.Assembly.Load(new System.Reflection.AssemblyName("Vivora.Domain")),
            typeof(Vivora.Application.Health.IDatabaseConnectivityProbe).Assembly,
            typeof(Vivora.Infrastructure.InfrastructureServiceCollectionExtensions).Assembly,
            typeof(HealthResponse).Assembly)
        .Build();

    /// <summary>
    /// Asserção de camada: nenhum tipo do namespace de origem depende de qualquer
    /// namespace da lista proibida. Violaciones são listadas na mensagem de falha.
    /// </summary>
    public static void AssertNoDependencyFrom(string originNamespace, string[] forbiddenNamespaces)
    {
        var violations =
            (from type in Architecture.Types
             where type.FullName.StartsWith(originNamespace + ".", StringComparison.Ordinal)
             from dependency in type.Dependencies
             let target = dependency.Target.FullName
             where forbiddenNamespaces.Any(
                 forbidden => target.StartsWith(forbidden, StringComparison.Ordinal))
             select $"{type.FullName} -> {target}")
            .Distinct()
            .OrderBy(violation => violation, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            violations.Count == 0,
            $"{originNamespace} não pode depender das camadas/referências proibidas:" +
            Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    /// <summary>Referências de framework banidas de Domain e Application (regra R3 do ADR-0001).</summary>
    public static string[] ForbiddenFrameworkReferences() =>
    [
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "Microsoft.AspNetCore",
    ];
}
