using Vivora.Application.Clinical.Repositories;
using Vivora.Application.Kernel;

namespace Vivora.Application.Clinical.Responses;

/// <summary>
/// Um item do prontuário na leitura comum (HU-012 AC5, HU-014 AC2/AC4): registro de
/// atendimento ou pedido de exames, identificado pelo autor (id e nome) e pela data, com o
/// texto vigente — a versão mais recente é a única que existe. O registro traz a consulta de
/// origem e o conteúdo; o pedido traz exames e instruções.
/// </summary>
/// <param name="Kind">Registro de atendimento ou pedido de exames.</param>
/// <param name="Id">Identidade do item.</param>
/// <param name="AuthorId">Autor do item.</param>
/// <param name="AuthorName">Nome de exibição do autor.</param>
/// <param name="AppointmentId">Consulta de origem do registro; nula no pedido.</param>
/// <param name="AppointmentStartsAt">Início absoluto (UTC) da consulta de origem; nulo no pedido.</param>
/// <param name="AppointmentEndsAt">Fim absoluto (UTC) da consulta de origem; nulo no pedido.</param>
/// <param name="Content">Texto do registro; nulo no pedido.</param>
/// <param name="Exams">Exames do pedido; nulos no registro.</param>
/// <param name="Instructions">Instruções do pedido; nulas no registro ou quando ausentes.</param>
/// <param name="CreatedAt">Instante de criação (UTC) — a posição na ordem cronológica.</param>
/// <param name="UpdatedAt">Instante da última edição (UTC).</param>
public sealed record ItemDoProntuarioResumo(
    ProntuarioItemTipo Kind, Guid Id, Guid AuthorId, string AuthorName,
    Guid? AppointmentId, DateTimeOffset? AppointmentStartsAt, DateTimeOffset? AppointmentEndsAt,
    string? Content, string? Exams, string? Instructions,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

/// <summary>
/// Prontuário único do paciente (HU-012 AC5): o titular identificado e a página cronológica
/// de registros e pedidos de exames de todos os autores — agregação de clinical_notes e
/// exam_requests, nunca tabela própria.
/// </summary>
/// <param name="PatientId">Paciente titular.</param>
/// <param name="PatientName">Nome de exibição do paciente.</param>
/// <param name="Items">Página de itens em ordem cronológica (crescente para o profissional; do mais recente ao mais antigo para o titular).</param>
public sealed record ProntuarioResumo(
    Guid PatientId, string PatientName, PagedList<ItemDoProntuarioResumo> Items)
{
    /// <summary>O prontuário a partir da página de linhas da leitura agregada.</summary>
    public static ProntuarioResumo From(Guid patientId, string? patientName, PagedList<ProntuarioItemLinha> linhas)
    {
        var itens = linhas.Select(linha => new ItemDoProntuarioResumo(
            linha.Kind, linha.Id, linha.ProfessionalId, linha.AuthorName,
            linha.AppointmentId, linha.AppointmentStartsAt, linha.AppointmentEndsAt,
            linha.Content, linha.Exams, linha.Instructions, linha.CreatedAt, linha.UpdatedAt))
            .ToList();

        return new ProntuarioResumo(
            patientId,
            patientName ?? string.Empty,
            new PagedList<ItemDoProntuarioResumo>(itens, linhas.TotalCount, linhas.PageNumber, linhas.PageSize));
    }
}
