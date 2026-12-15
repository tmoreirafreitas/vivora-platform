using Vivora.Application.Clinical.Responses;
using Vivora.Application.Kernel;
using Vivora.Domain.Clinical;

namespace Vivora.Application.Clinical.Repositories;

/// <summary>
/// Linha da leitura agregada do prontuário (HU-012 AC5, HU-014 AC4): registro de atendimento
/// (com a consulta de origem) ou pedido de exames (com exames e instruções), sempre com o
/// nome do autor — projeção de leitura da Infrastructure, nunca entidade de outro módulo
/// vazando para a Application. Os campos de um tipo ficam nulos na linha do outro.
/// </summary>
public sealed record ProntuarioItemLinha(
    ProntuarioItemTipo Kind, Guid Id, Guid ProfessionalId, string AuthorName,
    Guid? AppointmentId, DateTimeOffset? AppointmentStartsAt, DateTimeOffset? AppointmentEndsAt,
    string? Content, string? Exams, string? Instructions,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>
/// Recorte da leitura do prontuário: de qual paciente, opcionalmente de qual atendimento
/// (HU-015 AC4) e em que sentido da cronologia.
/// </summary>
/// <param name="PatientId">Titular do prontuário.</param>
/// <param name="AppointmentId">Atendimento cujos registros e pedidos vinculados interessam; nulo = todos.</param>
/// <param name="MaisRecentesPrimeiro">Verdadeiro na leitura do titular (HU-015); falso na do profissional.</param>
public sealed record ProntuarioRecorte(Guid PatientId, Guid? AppointmentId, bool MaisRecentesPrimeiro);

/// <summary>Linha da consulta realizada ainda sem registro: só o intervalo, para a tela de prontuário.</summary>
public sealed record ConsultaRealizadaSemRegistroLinha(
    Guid AppointmentId, DateTimeOffset StartsAt, DateTimeOffset EndsAt);

/// <summary>
/// Porta de clinical_notes (DER §3.1): o registro nasce, é lido e é editado pelo autor na
/// mesma fronteira transacional do caso de uso. A unicidade por consulta é do banco
/// (<c>ux_clinical_notes_appointment</c>); a pré-checagem aqui só transforma a corrida em
/// erro tipado de negócio, nunca em vazamento de persistência.
/// </summary>
public interface IClinicalNoteRepository
{
    /// <summary>Marca o registro novo para entrar na transação corrente do caso de uso.</summary>
    Task AddAsync(ClinicalNote note, CancellationToken cancellationToken);

    /// <summary>O registro da consulta, sem rastreio (leitura informativa).</summary>
    Task<ClinicalNote?> GetByAppointmentIdAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>O registro da consulta rastreado para o autor editar; nulo quando ainda não existe.</summary>
    Task<ClinicalNote?> GetByAppointmentIdTrackedAsync(Guid appointmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Página cronológica do prontuário do paciente — registros de atendimento e pedidos de
    /// exames intercalados (HU-012 AC5, HU-014 AC4) —, paginada na origem (Premissa V) com
    /// autor e consulta de origem já projetados — sem N+1. Crescente na leitura do
    /// profissional; do mais recente ao mais antigo na do titular (HU-015). Com
    /// <see cref="ProntuarioRecorte.AppointmentId"/>, só os itens daquele atendimento (HU-015 AC4).
    /// </summary>
    Task<PagedList<ProntuarioItemLinha>> ListByPatientPageAsync(
        ProntuarioRecorte recorte, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>Nome de exibição do paciente para o cabeçalho do prontuário; nulo quando não existe.</summary>
    Task<string?> GetPatientNameAsync(Guid patientId, CancellationToken cancellationToken);

    /// <summary>
    /// Página das consultas realizadas deste profissional com este paciente ainda sem
    /// registro, da mais recente à mais antiga, paginada na origem (Premissa V).
    /// </summary>
    Task<PagedList<ConsultaRealizadaSemRegistroLinha>> ListCompletedWithoutNotePageAsync(
        Guid professionalId, Guid patientId, int pagina, int tamanhoPagina, CancellationToken cancellationToken);

    /// <summary>
    /// Página dos pacientes com vínculo de atendimento com o profissional (HU-013 AC4), da
    /// consulta mais recente do par à mais antiga, com filtro opcional por trecho do nome
    /// (sem acento nem caixa) — paginada na origem (Premissa V).
    /// </summary>
    Task<PagedList<PacienteVinculadoResumo>> ListLinkedPatientsPageAsync(
        Guid professionalId, string? nome, int pagina, int tamanhoPagina, CancellationToken cancellationToken);
}
