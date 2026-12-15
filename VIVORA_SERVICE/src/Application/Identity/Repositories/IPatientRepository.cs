using Vivora.Domain.Identity;

namespace Vivora.Application.Identity.Repositories;

/// <summary>
/// Repositório da tabela-âncora do papel paciente (patients — DER §1.2, decisão M4): o
/// papel é declarado pela âncora, nunca por coluna role em users. O cadastro (AC1) cria a
/// âncora na mesma transação do user; a autenticação (AC3) lê a âncora para declarar o
/// papel no access JWT e na resposta da sessão.
/// </summary>
public interface IPatientRepository
{
    Task AddAsync(Patient patient, CancellationToken cancellationToken);

    Task<Patient?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
