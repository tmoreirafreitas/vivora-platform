using Vivora.Application.Kernel;
using Vivora.Domain.Kernel;
using Vivora.Domain.Notifications;
using Vivora.Domain.Scheduling;

namespace Vivora.Application.Scheduling.Repositories;

/// <summary>
/// Persistência de appointments (DER §2.4) e do vínculo na mesma fronteira transacional. As
/// leituras de sobreposição são sempre limitadas ao sujeito e ao período — nunca a agenda inteira
/// de ninguém (Premissa V). A confirmação do agendamento é a borda onde a garantia do banco
/// (as duas EXCLUDE do ADR-0005) se converte em erro de negócio tipado: o perdedor da disputa
/// recebe o conflito correspondente e nenhuma linha persiste (nem a consulta, nem o vínculo).
/// </summary>
public interface IAppointmentRepository
{
    /// <summary>Consultas de pé do profissional que cruzam [from, to), em ordem de início.</summary>
    Task<IReadOnlyList<Appointment>> ListOverlappingByProfessionalAsync(
        Guid professionalId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    /// <summary>Consultas de pé do paciente que cruzam [from, to), em ordem de início.</summary>
    Task<IReadOnlyList<Appointment>> ListOverlappingByPatientAsync(
        Guid patientId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken);

    /// <summary>
    /// Próximas consultas do paciente: agendadas e canceladas (HU-009 AC3 — o paciente vê o
    /// cancelamento na própria lista) com início a partir de <paramref name="now"/>, em ordem
    /// crescente de início (desempate pelo id), paginadas na origem (Premissa V). Realizada e
    /// passada não são próximas — histórico é da HU-015.
    /// </summary>
    Task<PagedList<Appointment>> ListUpcomingByPatientAsync(
        Guid patientId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>
    /// Histórico do paciente (HU-015 AC1): todas as consultas do titular, de qualquer situação
    /// e instante — ou só as de <paramref name="status"/>, quando informado —, da mais recente
    /// à mais antiga pelo início (desempate pelo id), paginadas na origem (Premissa V).
    /// </summary>
    Task<PagedList<Appointment>> ListHistoryByPatientAsync(
        Guid patientId, string? status, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>
    /// Agenda futura do profissional (HU-009 AC1): consultas de qualquer status com início a
    /// partir de <paramref name="now"/>, em ordem crescente de início (desempate pelo id),
    /// paginadas na origem (Premissa V) — a agenda mostra também as já canceladas/realizadas,
    /// para o profissional ver o desfecho; a passada fica para o histórico (HU-015).
    /// </summary>
    Task<PagedList<Appointment>> ListUpcomingByProfessionalAsync(
        Guid professionalId, DateTimeOffset now, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>
    /// Leitura rastreada de uma consulta do próprio profissional para transição de estado
    /// (cancelar/marcar realizada, HU-009): consulta de outro profissional devolve nula, como a
    /// inexistente — o caso de uso responde o mesmo 404 para as duas (anti-enumeração).
    /// </summary>
    Task<Appointment?> GetByIdAndProfessionalIdTrackedAsync(
        Guid appointmentId, Guid professionalId, CancellationToken cancellationToken);

    /// <summary>
    /// Leitura rastreada de uma consulta do próprio paciente para cancelar/remarcar (HU-010):
    /// consulta de outro paciente devolve nula, como a inexistente — o caso de uso responde o
    /// mesmo 404 para as duas (anti-enumeração).
    /// </summary>
    Task<Appointment?> GetByIdAndPatientIdTrackedAsync(
        Guid appointmentId, Guid patientId, CancellationToken cancellationToken);

    /// <summary>
    /// Leitura sem rastreio de uma consulta pelo id (contrato consumidor do Clinical,
    /// HU-012): o adaptador de Scheduling traduz para o resumo que o registro de
    /// atendimento consome — paciente, profissional, estado e intervalo.
    /// </summary>
    Task<Appointment?> GetByIdAsync(
        Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Existe vínculo de atendimento deste par (leitura do contrato do Clinical, HU-012 —
    /// a tabela <c>care_links</c> é de Scheduling e só ela a consulta, ADR-0001/R4).
    /// </summary>
    Task<bool> ExistsCareLinkAsync(
        Guid patientId, Guid professionalId, CancellationToken cancellationToken);

    /// <summary>
    /// Persiste a remarcação já aplicada à consulta rastreada (HU-010): o UPDATE do intervalo
    /// numa transação — o horário antigo é liberado e o novo garantido no mesmo commit, então a
    /// consulta nunca fica sem horário. A violação de uma das EXCLUDE volta como o erro de
    /// negócio da constraint violada e a atualização desfaz inteira: a consulta original
    /// permanece no horário antigo.
    /// </summary>
    Task<Result<Appointment>> SaveRescheduledBookingAsync(
        Appointment appointment, IReadOnlyList<Notification> notificacoesNovas, CancellationToken cancellationToken);

    /// <summary>
    /// Confirma a consulta e cria o vínculo do par na mesma transação (o vínculo é idempotente:
    /// par já vinculado não duplica nem falha). As notificações do evento (HU-011) entram na mesma
    /// transação — a consulta confirmada e a comunicação são um só commit (ADR-0009 item 1). A
    /// violação de uma das EXCLUDE volta como o erro de negócio da constraint violada — disputa do
    /// profissional ou sobreposição do paciente — e desfaz tudo, notificações inclusas.
    /// </summary>
    Task<Result<Appointment>> SaveNewBookingAsync(
        Appointment appointment, CareLink careLink, IReadOnlyList<Notification> notificacoes,
        CancellationToken cancellationToken);
}
