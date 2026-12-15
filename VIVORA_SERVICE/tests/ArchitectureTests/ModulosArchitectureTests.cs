namespace Vivora.ArchitectureTests;

/// <summary>
/// Convenção dos módulos de negócio (mapa do ADR-0001): todo tipo de Application deve
/// residir no namespace de um módulo aprovado — módulos são organização interna, não
/// projetos (nenhum tipo vazio é criado aqui; a regra passa a valer quando o módulo nascer).
/// </summary>
public sealed class ModulosArchitectureTests
{
    private static readonly string[] ApprovedNamespaces =
    [
        // módulos de negócio do mapa do ADR-0001
        "Vivora.Application.Catalog",
        "Vivora.Application.Identity",
        "Vivora.Application.Profiles",
        "Vivora.Application.Availability",
        "Vivora.Application.Scheduling",
        "Vivora.Application.Notifications",
        "Vivora.Application.Clinical",
        // transversal da fundação (sonda de saúde do banco + kernel Result do ADR-0008)
        "Vivora.Application.Health",
        "Vivora.Application.Kernel",
    ];

    [Fact]
    public void Deve_ResidirEmNamespaceDeModuloAprovado_QuandoTipoEstiverEmApplication()
    {
        var outOfConvention = ProductionArchitecture.Architecture.Types
            .Where(type => type.FullName.StartsWith("Vivora.Application.", StringComparison.Ordinal))
            .Where(type => !ApprovedNamespaces.Any(
                approved => type.FullName.StartsWith(approved + ".", StringComparison.Ordinal)))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            outOfConvention.Count == 0,
            "Tipos fora dos namespaces de módulo aprovados:" +
            Environment.NewLine + string.Join(Environment.NewLine, outOfConvention));
    }
}
