using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Vivora.ArchitectureTests;

/// <summary>
/// ADR-0008 regras 1, 7 e 10 + ADR-0014 (verificação por teste de arquitetura): existe UM único par de
/// tipos de resultado no sistema (`Result`/`Result&lt;T&gt;` do kernel do Domínio) e
/// Domain/Application só lançam a base (b) — `InvariantViolationException` (invariante violada
/// por erro de programação) — nunca a base (a) de falha técnica nem `System.Exception` direto.
/// A regra 1 usa o grafo de dependências do ArchUnitNET; a regra 7 usa varredura de IL
/// (Mono.Cecil): o grafo de tipos marca System.Exception em TODO método async — a state
/// machine gerada pelo compilador chama `AsyncTaskMethodBuilder&lt;T&gt;.SetException`
/// (encaminhamento de exceção do compilador, não código do desenvolvedor) — e tornaria a
/// regra inaplicável a código assíncrono. O IL distingue com precisão o que a regra 7
/// fiscaliza: captura = cláusula do handler; lançamento = newobj do tipo de exceção.
/// </summary>
public sealed class ResultCanonicoArchitectureTests
{
    /// <summary>
    /// Segundo mecanismo de resultado proibido (regra 1): nenhum tipo fora do kernel pode se
    /// chamar `Result` nem nascer com os nomes clássicos de bibliotecas de Result/Either.
    /// </summary>
    private static readonly string[] ForbiddenResultTypeNames =
    [
        "Outcome", "Either", "TryResult", "OperationResult", "FluentResult",
    ];

    [Fact]
    public void Deve_ExistirUmUnicoTipoDeResultado_QuandoVarremosAsAssembliesDeProducao()
    {
        var suspicious = ProductionArchitecture.Architecture.Types
            .Where(type => type.FullName!.StartsWith("Vivora.", StringComparison.Ordinal))
            .Where(type => type.FullName.EndsWith("Result", StringComparison.Ordinal)
                           || type.FullName.EndsWith("Result`1", StringComparison.Ordinal)
                           || ForbiddenResultTypeNames.Any(
                               forbidden => type.Name.Equals(forbidden, StringComparison.Ordinal)))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        // O par canônico do ADR-0008 vive em Vivora.Domain.Kernel (ADR-0014); qualquer tipo de
        // resultado fora dele viola a forma única (regra 1).
        var foraDoKernel = suspicious
            .Where(name => !name.StartsWith("Vivora.Domain.Kernel.", StringComparison.Ordinal))
            .ToList();

        Assert.True(
            foraDoKernel.Count == 0,
            "Tipos de resultado fora do kernel canônico Vivora.Domain.Kernel (ADR-0008 regra 1 + ADR-0014):" +
            Environment.NewLine + string.Join(Environment.NewLine, foraDoKernel));
    }

    /// <summary>
    /// Nomes proibidos exatos (regra 7): a base (a) de falha técnica direta e a base do BCL.
    /// </summary>
    private static readonly string[] ForbiddenExceptionNames =
    [
        "System.Exception", "System.ApplicationException",
    ];

    /// <summary>Prefixo da camada Infrastructure — proibida em Domain/Application.</summary>
    private const string ForbiddenInfrastructurePrefix = "Vivora.Infrastructure";

    /// <summary>
    /// Base (a) de falha técnica do kernel — nasce na Infrastructure e é tratada no limite
    /// pela Api; Domain/Application não lançam nem capturam (ADR-0008 regra 7).
    /// </summary>
    private const string ForbiddenTechnicalFailure =
        "Vivora.Application.Kernel.TechnicalFailureException";

    /// <summary>
    /// As próprias bases de exceção do kernel herdam de System.Exception por definição —
    /// essa relação é estrutural, não uso. A regra vale para quem LANÇA/CAPTURA nas camadas.
    /// </summary>
    private static readonly string[] KernelExceptionBases =
    [
        "Vivora.Domain.Kernel.InvariantViolationException",
        "Vivora.Application.Kernel.TechnicalFailureException",
    ];

    private static bool IsForbidden(string? typeName) =>
        typeName is not null
        && (ForbiddenExceptionNames.Contains(typeName, StringComparer.Ordinal)
            || typeName.StartsWith(ForbiddenInfrastructurePrefix, StringComparison.Ordinal)
            || typeName == ForbiddenTechnicalFailure);

    /// <summary>
    /// Regra 7 do ADR-0008: Domain/Application só lançam/capturam InvariantViolationException
    /// (base b — invariante violada por erro de programação). System.Exception direto, a base
    /// (a) de falha técnica, System.ApplicationException e qualquer tipo de Infrastructure são
    /// proibidos nessas camadas.
    /// A varredura é por IL (Mono.Cecil, já na cadeia de dependências do ArchUnitNET):
    /// captura = cláusula Catch/Filter cujo tipo capturado é proibido; lançamento/uso = newobj
    /// do tipo proibido; além das assinaturas (herança, interfaces, campos, retorno e
    /// parâmetros), que o grafo de tipos também cobria. O plumbing SetException das state
    /// machines async é uma call — corretamente ignorado.
    /// Limitação documentada: `throw` de instância já carregada (campo/variável) sem newobj não
    /// é detectado — padrão inexistente nas camadas e coberto por revisão.
    /// </summary>
    [Fact]
    public void Deve_SoDependerDaBaseDeInvariante_QuandoDomainOuApplicationTrataremExcecao()
    {
        var violations = new List<string>();

        foreach (var assemblyPath in new[]
        {
            typeof(Vivora.Domain.Identity.User).Assembly.Location,
            typeof(Vivora.Domain.Kernel.Result).Assembly.Location,
        })
        {
            using var assembly = AssemblyDefinition.ReadAssembly(assemblyPath);

            foreach (var type in assembly.MainModule.GetTypes())
            {
                if (KernelExceptionBases.Contains(type.FullName, StringComparer.Ordinal))
                    continue;

                // Tipos gerados pelo compilador (state machines async) não são código do
                // desenvolvedor: a state machine async carrega um catch-all System.Exception
                // que encaminha a exceção ao builder (SetException) — plumbing do compilador,
                // não captura do desenvolvedor. O skip vale só para esse catch-all; lançamentos
                // (newobj) e capturas específicas dentro do corpo async continuam cobertos.
                var geradoPeloCompilador = type.CustomAttributes.Any(
                    attribute => attribute.AttributeType.FullName
                        == "System.Runtime.CompilerServices.CompilerGeneratedAttribute");

                // Assinaturas estruturais: herança e interfaces.
                if (IsForbidden(type.BaseType?.FullName))
                    violations.Add($"{type.FullName} [herança] -> {type.BaseType!.FullName}");

                foreach (var implemented in type.Interfaces)
                {
                    if (IsForbidden(implemented.InterfaceType.FullName))
                        violations.Add(
                            $"{type.FullName} [interface] -> {implemented.InterfaceType.FullName}");
                }

                foreach (var field in type.Fields)
                {
                    if (IsForbidden(field.FieldType.FullName))
                        violations.Add($"{type.FullName} [campo] -> {field.FieldType.FullName}");
                }

                foreach (var method in type.Methods)
                {
                    if (IsForbidden(method.ReturnType.FullName))
                        violations.Add(
                            $"{type.FullName}::{method.Name} [retorno] -> {method.ReturnType.FullName}");

                    foreach (var parameter in method.Parameters)
                    {
                        if (IsForbidden(parameter.ParameterType.FullName))
                            violations.Add(
                                $"{type.FullName}::{method.Name} [parâmetro] -> {parameter.ParameterType.FullName}");
                    }

                    var body = method.Body;
                    if (body is null)
                        continue;

                    // Captura: cláusulas Catch/Filter cujo tipo capturado é proibido.
                    foreach (var handler in body.ExceptionHandlers)
                    {
                        if (handler.HandlerType is not (ExceptionHandlerType.Catch or ExceptionHandlerType.Filter))
                            continue;

                        var tipoCapturado = handler.CatchType?.FullName;

                        // O catch-all System.Exception das state machines async é plumbing do
                        // compilador (encaminha ao SetException) — não é captura do desenvolvedor.
                        if (geradoPeloCompilador && tipoCapturado == "System.Exception")
                            continue;

                        if (IsForbidden(tipoCapturado))
                            violations.Add(
                                $"{type.FullName}::{method.Name} [catch] -> {tipoCapturado}");
                    }

                    // Lançamento/instanciação: newobj de tipo proibido (throw new X). O
                    // operando do newobj é o construtor (MethodReference) — o tipo proibido é
                    // o DeclaringType do construtor.
                    foreach (var instruction in body.Instructions)
                    {
                        if (instruction.OpCode.Code != Code.Newobj)
                            continue;

                        if (instruction.Operand is MethodReference construtor
                            && IsForbidden(construtor.DeclaringType.FullName))
                            violations.Add(
                                $"{type.FullName}::{method.Name} [newobj] -> {construtor.DeclaringType.FullName}");
                    }
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Domain/Application só podem lançar/capturar InvariantViolationException (base b, ADR-0008 regra 7):" +
            Environment.NewLine + string.Join(
                Environment.NewLine,
                violations.Distinct().OrderBy(violation => violation, StringComparer.Ordinal)));
    }
}