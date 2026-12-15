namespace Vivora.Application.Clinical.Responses;

/// <summary>
/// Um paciente da lista do profissional (HU-013 AC4): só quem tem vínculo de atendimento com
/// ele, com a consulta mais recente do par (qualquer situação — o vínculo nasce no
/// agendamento e sobrevive ao cancelamento) e o total de registros do prontuário único.
/// </summary>
/// <param name="PatientId">Paciente vinculado.</param>
/// <param name="PatientName">Nome de exibição do paciente.</param>
/// <param name="LatestAppointmentStartsAt">Início (UTC) da consulta mais recente do par; nulo se não houver.</param>
/// <param name="NotesCount">Registros no prontuário do paciente, de todos os autores.</param>
public sealed record PacienteVinculadoResumo(
    Guid PatientId, string PatientName, DateTimeOffset? LatestAppointmentStartsAt, int NotesCount);
