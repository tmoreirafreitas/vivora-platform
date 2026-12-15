using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Responses;

namespace Vivora.Application.Profiles.Services;

/// <summary>
/// Contrato consumidor do módulo Profiles com o Identity (ADR-0001 R1/R2 — a conta é do
/// Identity; o credenciamento é de Profiles): provisiona user + âncora professionals + sessão
/// (access JWT e refresh pendente de gravação) de um profissional, sem consolidar — quem
/// chama detém a transação única do cadastro (user, credenciamento e especialidades
/// nascem ou morrem juntos). O e-mail já chega normalizado (trim + minúsculas) pelo caso de
/// uso; a duplicidade devolve o erro tipado email-duplicado da HU-002, e a corrida entre
/// cadastros simultâneos fecha na constraint ux_users_email via unit of work.
/// </summary>
public interface IProfessionalAccountProvisioner
{
    Task<Result<SessaoEmitida>> ProvisionWithSessionAsync(
        string nome,
        string emailNormalizado,
        string senha,
        CancellationToken cancellationToken);
}
