using Vivora.Domain.Kernel;
using Vivora.Application.Identity.Repositories;
using Vivora.Application.Identity.Security;

namespace Vivora.Application.Identity.Services;

/// <summary>
/// Resolução do papel pela tabela-âncora (decisão M4): exatamente uma âncora por conta —
/// patients declara paciente, professionals declara profissional, admins declara
/// administrador. Conta sem âncora (ou com duas) é estado impossível pelos fluxos de
/// cadastro e pelo seed (user + âncora nascem na mesma transação): violação de invariante
/// de dados, não condição de negócio — exceção da base (b) de ADR-0008, tratada no limite
/// pela Api. Compartilhado por login, renovação e sessão atual para os três fluxos nunca
/// divergirem sobre o papel emitido no JWT.
/// </summary>
public sealed class AccountRoleResolver(
    IPatientRepository patientRepository,
    IProfessionalRepository professionalRepository,
    IAdminRepository adminRepository)
{
    public async Task<string> ResolveAsync(Guid userId, CancellationToken cancellationToken)
    {
        // As três âncoras são consultadas: "exatamente uma" precisa enxergar o caso
        // impossível de duas para tratá-lo como invariante violado, não como paciente.
        var paciente = await patientRepository.GetByIdAsync(userId, cancellationToken);
        var profissional = await professionalRepository.GetByIdAsync(userId, cancellationToken);
        var administrador = await adminRepository.GetByIdAsync(userId, cancellationToken);

        return (paciente, profissional, administrador) switch
        {
            ({ }, null, null) => IdentityRoles.Paciente,
            (null, { }, null) => IdentityRoles.Profissional,
            (null, null, { }) => IdentityRoles.Admin,
            _ => throw new InvariantViolationException(
                $"A conta {userId} não possui exatamente uma tabela-âncora de papel (invariante M4)."),
        };
    }
}
