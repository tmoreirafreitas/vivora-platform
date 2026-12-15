using Vivora.Domain.Kernel;

namespace Vivora.Domain.Catalog;

/// <summary>
/// Especialidade do catálogo fixo do produto (DER §1.3): referência de leitura, sem escrita
/// pelo usuário — profissional nenhum cria especialidade nova. O <c>code</c> é a chave estável
/// do seed (sobrevive a renomeação do nome); <c>active</c> permite desativar preservando o
/// histórico de quem já declarou a especialidade, sem DELETE de catálogo. O nascimento é só
/// pela fábrica, que protege código e nome não vazios.
/// </summary>
public sealed class Specialty
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public bool Active { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless (e o seed usa a fábrica).
    private Specialty()
    {
    }

    /// <summary>Fábrica da especialidade de referência: identidade, código e nome obrigatórios.</summary>
    public static Specialty Create(Guid id, string code, string name, bool active, DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A especialidade precisa de identidade não vazia.");

        if (string.IsNullOrWhiteSpace(code))
            throw new InvariantViolationException("A especialidade precisa de código estável não vazio.");

        if (string.IsNullOrWhiteSpace(name))
            throw new InvariantViolationException("A especialidade precisa de nome não vazio.");

        return new Specialty
        {
            Id = id,
            Code = code,
            Name = name,
            Active = active,
            CreatedAt = createdAt,
        };
    }
}
