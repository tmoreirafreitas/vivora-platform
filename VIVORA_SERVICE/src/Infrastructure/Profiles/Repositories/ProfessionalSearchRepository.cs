using Microsoft.EntityFrameworkCore;
using Vivora.Application.Kernel;
using Vivora.Application.Profiles.Repositories;
using Vivora.Application.Profiles.Responses;
using Vivora.Domain.Catalog;
using Vivora.Domain.Identity;
using Vivora.Domain.Profiles;
using Vivora.Infrastructure.Persistence;

namespace Vivora.Infrastructure.Profiles.Repositories;

/// <summary>
/// Leitura da busca pública (HU-006): o predicado de publicação da política única de
/// Profiles (aprovado + completo, R09) traduzido para a consulta — credenciamento
/// <c>approved</c> com JOIN interno no local (exige a linha) e no vínculo da própria
/// especialidade filtrada (exige ao menos um vínculo, o dela). Pagina e ordena na
/// origem (Premissa V: nome de exibição A–Z, desempate pelo identificador) e enriquece
/// a página com as especialidades de todos os profissionais dela em uma única consulta
/// em lote — nunca linha a linha (sem N+1), como a fila da HU-005.
/// </summary>
internal sealed class ProfessionalSearchRepository(VivoraDbContext context) : IProfessionalSearchRepository
{
    /// <summary>
    /// Configuração de texto da busca por localidade (ADR-0015): criada pela migration
    /// `BuscaDeProfissionais` (cópia do português remapeada com unaccent + stemming).
    /// </summary>
    private const string BuscaConfiguracao = "vivora_busca_pt";
    public async Task<PagedList<ProfissionalEncontradoLeitura>> SearchAsync(
        Guid specialtyId, string? localidade, int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        var consulta = context.Set<ProfessionalCredentialing>()
            .AsNoTracking()
            .Where(c => c.Status == CredentialingStatus.Approved)
            .Join(
                context.Set<ProfessionalSpecialty>(),
                c => c.ProfessionalId,
                ps => ps.ProfessionalId,
                (c, ps) => new { c, ps })
            .Where(x => x.ps.SpecialtyId == specialtyId)
            .Join(
                context.Set<ProfessionalLocation>(),
                x => x.c.ProfessionalId,
                l => l.ProfessionalId,
                (x, l) => new { x.c, l });

        if (localidade is not null)
        {
            // Um termo, "cidade ou região" (AC2): casamento por token via full-text
            // search (ADR-0015) sobre cidade + região concatenadas — a configuração
            // dobra o acento e reduz à raiz morfológica em português dos dois lados, e
            // o índice GIN da migration sustenta a mesma expressão. O termo do usuário
            // entra como texto plano (plainto): operadores nunca executam, e termo sem
            // lexema não casa nada.
            consulta = consulta.Where(x => EF.Functions
                .ToTsVector(BuscaConfiguracao, x.l.City + " " + (x.l.Region ?? string.Empty))
                .Matches(EF.Functions.PlainToTsQuery(BuscaConfiguracao, localidade)));
        }

        var pagina = await consulta
            .Join(
                context.Set<User>(),
                x => x.c.ProfessionalId,
                u => u.Id,
                (x, u) => new
                {
                    ProfissionalId = x.c.ProfessionalId,
                    u.FullName,
                    x.l.Address,
                    x.l.City,
                    x.l.Region,
                })
            .OrderBy(linha => linha.FullName)
            .ThenBy(linha => linha.ProfissionalId)
            .ToPagedListAsync(pageNumber, pageSize, cancellationToken);

        if (pagina.Count == 0)
        {
            return new PagedList<ProfissionalEncontradoLeitura>(
                [], pagina.TotalCount, pagina.PageNumber, pagina.PageSize);
        }

        var professionalIds = pagina.Select(linha => linha.ProfissionalId).ToList();
        var especialidadesPorProfissional =
            await CarregarEspecialidadesAsync(professionalIds, cancellationToken);

        var itens = pagina.Select(linha => new ProfissionalEncontradoLeitura(
            linha.ProfissionalId,
            linha.FullName,
            especialidadesPorProfissional.TryGetValue(
                linha.ProfissionalId, out var especialidades) ? especialidades : [],
            new LocalAtendimentoResumo(linha.Address, linha.City, linha.Region))).ToList();

        return new PagedList<ProfissionalEncontradoLeitura>(
            itens, pagina.TotalCount, pagina.PageNumber, pagina.PageSize);
    }

    private async Task<Dictionary<Guid, IReadOnlyList<EspecialidadeVinculadaResumo>>> CarregarEspecialidadesAsync(
        List<Guid> professionalIds, CancellationToken cancellationToken)
    {
        var linhas = await context.Set<ProfessionalSpecialty>()
            .AsNoTracking()
            .Where(link => professionalIds.Contains(link.ProfessionalId))
            .Join(
                context.Set<Specialty>(),
                link => link.SpecialtyId,
                specialty => specialty.Id,
                (link, specialty) => new
                {
                    link.ProfessionalId,
                    Id = specialty.Id,
                    specialty.Code,
                    specialty.Name,
                })
            .OrderBy(linha => linha.Name)
            .ThenBy(linha => linha.Code)
            .ToListAsync(cancellationToken);

        return linhas
            .GroupBy(linha => linha.ProfessionalId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<EspecialidadeVinculadaResumo>)group
                    .Select(linha => new EspecialidadeVinculadaResumo(linha.Id, linha.Code, linha.Name))
                    .ToList());
    }
}
