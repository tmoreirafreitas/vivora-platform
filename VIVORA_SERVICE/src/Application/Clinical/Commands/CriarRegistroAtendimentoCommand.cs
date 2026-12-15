namespace Vivora.Application.Clinical.Commands;

/// <summary>
/// Comando de criação do registro de atendimento (HU-012 AC1): quem registra é o sub do JWT
/// da borda, nunca um id do corpo; a consulta é a do caminho, e o conteúdo é o texto livre.
/// </summary>
/// <param name="ProfessionalId">Autor — profissional dono da consulta.</param>
/// <param name="AppointmentId">Consulta realizada de origem.</param>
/// <param name="Content">Texto livre do atendimento (aparado no domínio).</param>
public sealed record CriarRegistroAtendimentoCommand(
    Guid ProfessionalId, Guid AppointmentId, string? Content);
