using Vivora.Domain.Kernel;

namespace Vivora.Domain.Profiles;

/// <summary>
/// Local único de atendimento do profissional (DER §1.6): o endereço presencial onde ele
/// atende, com cidade como eixo do refinamento da busca (HU-006). Um único por profissional
/// — a unicidade mora no banco (<c>ux_professional_locations_professional</c>); aqui a
/// entidade protege a própria forma: cidade sempre presente e aparada, endereço e região
/// opcionais (em branco viram nulos, nunca texto vazio). Editar o local vale imediatamente,
/// sem nova validação do administrador (HU-004 AC4) — publicar é derivado do credenciamento
/// aprovado, não desta entidade.
/// </summary>
public sealed class ProfessionalLocation
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    public Guid ProfessionalId { get; private set; }

    /// <summary>Endereço de exibição no perfil público; opcional (a busca refina por cidade/região).</summary>
    public string? Address { get; private set; }

    /// <summary>Cidade do atendimento — eixo do refinamento da busca (HU-006); texto livre nesta etapa (pendência P1 do DER).</summary>
    public string City { get; private set; } = string.Empty;

    /// <summary>Região/localidade complementar da cidade; opcional.</summary>
    public string? Region { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private ProfessionalLocation()
    {
    }

    /// <summary>
    /// Fábrica do local: exige identidade, profissional e cidade não vazia. Os textos chegam
    /// aparados; endereço e região em branco viram nulos. Argumento inválido é erro de
    /// programação — a borda já exigiu cidade — e sai como violação de invariante (base b do
    /// ADR-0008).
    /// </summary>
    public static ProfessionalLocation Create(
        Guid id, Guid professionalId, string? address, string city, string? region, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O local de atendimento precisa de identidade não vazia.");

        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O local de atendimento precisa do profissional identificado.");

        return new ProfessionalLocation
        {
            Id = id,
            ProfessionalId = professionalId,
            Address = TrimOrNull(address),
            City = RequireCity(city),
            Region = TrimOrNull(region),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Troca o endereço/cidade/região do local único (mesmas proteções da fábrica) e marca a
    /// atualização. A identidade e o profissional não mudam: é o mesmo local, editado.
    /// </summary>
    public void Update(string? address, string city, string? region, DateTimeOffset updatedAt)
    {
        Address = TrimOrNull(address);
        City = RequireCity(city);
        Region = TrimOrNull(region);
        UpdatedAt = updatedAt;
    }

    private static string RequireCity(string city)
    {
        var trimmed = (city ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            throw new InvariantViolationException("O local de atendimento precisa da cidade.");

        return trimmed;
    }

    private static string? TrimOrNull(string? value)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}
