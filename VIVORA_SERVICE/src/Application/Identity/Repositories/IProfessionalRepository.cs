using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Persistência da tabela-âncora professionals (DER §1.2 / M4): o id é o do user — a âncora
/// nunca gera id próprio. Mesma forma do repositório de pacientes; a leitura por id serve à
/// resolução do papel no login/sessão (HU-003).
/// </summary>
public interface IProfessionalRepository
{
    Task AddAsync(Professional professional, CancellationToken cancellationToken);

    Task<Professional?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
