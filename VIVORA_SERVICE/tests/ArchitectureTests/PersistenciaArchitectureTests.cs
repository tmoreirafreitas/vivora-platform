using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Vivora.ArchitectureTests;

/// <summary>
/// Fronteira de persistência da Premissa IV [B] da
/// constituição: o `DbContext` é interno à Infrastructure, não declara `DbSet`s (acesso
/// somente via `Set&lt;T&gt;()` nos repositórios), nenhum tipo de infraestrutura carrega
/// prefixo de mecanismo (`Ef*` — só há um meio de persistência) e a borda HTTP não
/// conhece o contexto nem para aplicar migrations. A localização do tipo é por nome,
/// para o teste valer antes e depois da refatoração que ele exige.
/// </summary>
public sealed class PersistenciaArchitectureTests
{
    private const string DbContextTypeName = "Vivora.Infrastructure.Persistence.VivoraDbContext";

    private static Type DbContextType() =>
        typeof(Vivora.Infrastructure.InfrastructureServiceCollectionExtensions).Assembly.GetType(DbContextTypeName)
        ?? throw new InvalidOperationException($"Tipo {DbContextTypeName} não encontrado na Infrastructure.");

    private static System.Reflection.Assembly InfrastructureAssembly() =>
        typeof(Vivora.Infrastructure.InfrastructureServiceCollectionExtensions).Assembly;

    [Fact]
    public void Deve_Manter_DbContext_ComVisibilidadeInterna_QuandoPersistenciaEstiverEncapsulada()
    {
        Assert.True(
            DbContextType().IsNotPublic,
            "VivoraDbContext deve ser internal: DbContext e implementações só existem dentro da Infrastructure (Premissa IV).");
    }

    [Fact]
    public void Deve_NaoDeclararPropriedadesDbSet_NoDbContext_QuandoAcessoForViaSet()
    {
        var dbSets = DbContextType()
            .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Where(property =>
                property.PropertyType.IsGenericType &&
                property.PropertyType.GetGenericTypeDefinition().Name == "DbSet`1" &&
                property.PropertyType.Namespace?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true)
            .Select(property => property.Name)
            .ToList();

        Assert.True(
            dbSets.Count == 0,
            $"VivoraDbContext não declara DbSets (acesso via Set<T>() nos repositórios); encontrados: {string.Join(", ", dbSets)}");
    }

    [Fact]
    public void Deve_NaoExistirTipoComPrefixoEf_NaInfrastructure_QuandoSoHaUmMeioDePersistencia()
    {
        var prefixed = InfrastructureAssembly().DefinedTypes
            .Where(type => !type.IsNested && type.Name.StartsWith("Ef", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ToList();

        Assert.True(
            prefixed.Count == 0,
            $"Nenhum tipo da Infrastructure usa prefixo Ef (só existe EF Core como persistência); encontrados: {string.Join(", ", prefixed)}");
    }

    [Fact]
    public void Deve_ImpedirApi_DeDependerDoDbContext_QuandoMigrationEhAplicadaPelaInfrastructure()
    {
        // Program.cs vive no namespace global (composition root) e é o único ponto de
        // contato Api → Infrastructure admitido — mas nem ele conhece o DbContext:
        // quem aplica a migration é a própria camada de persistência. A varredura é
        // sobre as TypeReferences da assembly da Api (o ArchUnitNET não enxerga o
        // corpo dos top-level statements do Program).
        var apiAssemblyPath = typeof(Vivora.Api.Health.Responses.HealthResponse).Assembly.Location;
        using var stream = File.OpenRead(apiAssemblyPath);
        using var peReader = new PEReader(stream);
        var reader = peReader.GetMetadataReader();

        var referencias = reader.TypeReferences
            .Select(handle => reader.GetTypeReference(handle))
            .Select(reference => $"{reader.GetString(reference.Namespace)}.{reader.GetString(reference.Name)}")
            .Where(fullName => fullName.StartsWith(DbContextTypeName, StringComparison.Ordinal))
            .ToList();

        Assert.True(
            referencias.Count == 0,
            $"A Api não pode referenciar o VivoraDbContext (migration é responsabilidade da Infrastructure); referências: {string.Join(", ", referencias)}");
    }
}
