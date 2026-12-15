import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { BuscarProfissionais } from './buscar-profissionais';
import {
  SESSION_BRIDGE,
  SessionBridge,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-006: a busca pública do visitante — escolhe a especialidade (obrigatória), pode
// refinar por cidade ou região, vê os profissionais publicados em cartões com link para
// a página pública do perfil e, sem resultado, um estado vazio que orienta o ajuste.
// O login só será exigido ao agendar (HU-008): aqui ninguém precisa de sessão.

const CARDIOLOGIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa8';
const PROFISSIONAL_ID = 'c5bff5dc-0000-7000-8000-000000000001';
const PROFISSIONAL_DOIS_ID = 'c5bff5dc-0000-7000-8000-000000000002';

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

function paginaDeProfissionais(
  itens: unknown[],
  overrides: Record<string, unknown> = {},
): Record<string, unknown> {
  return {
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: itens.length,
    totalPaginas: 1,
    temProximaPagina: false,
    temPaginaAnterior: false,
    ...overrides,
  };
}

const PAGINA_CATALOGO = {
  itens: [{ id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' }],
  pagina: 1,
  tamanhoPagina: 100,
  totalRegistros: 1,
  totalPaginas: 1,
  temProximaPagina: false,
  temPaginaAnterior: false,
};

const ITEM = {
  profissionalId: PROFISSIONAL_ID,
  nome: 'Dra. Ana Souza',
  especialidades: [
    { id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' },
  ],
  local: { endereco: 'Rua das Flores, 100', cidade: 'Campo Grande', regiao: 'Centro' },
};

const ITEM_DOIS = {
  profissionalId: PROFISSIONAL_DOIS_ID,
  nome: 'Dr. Bruno Lima',
  especialidades: [
    { id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' },
  ],
  local: { endereco: null, cidade: 'Dourados', regiao: null },
};

describe('BuscarProfissionais', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await render(BuscarProfissionais, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);

    // A casca (AppShell) ancora o arranque no app real; sozinha, a busca não
    // dispara renovação — caminho do visitante anônimo (AC5).
    await assentar();
  });

  afterEach(() => {
    // A busca consulta o próximo horário livre de cada resultado (§7.1);
    // os testes antigos não ligam para ele — esvazia o que sobrou.
    for (const requisicao of httpMock.match((req) =>
      req.url.includes('/horarios-livres'),
    )) {
      requisicao.flush({
        itens: [],
        pagina: 1,
        tamanhoPagina: 1,
        totalRegistros: 0,
        totalPaginas: 0,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    }
    httpMock.verify();
  });

  function carregarCatalogo(): void {
    // O AuthApiService monta a URL com a query embutida — casa pelo prefixo.
    httpMock
      .expectOne((req) =>
        req.urlWithParams.startsWith(`${SessionPaths.especialidades}?pagina=1`),
      )
      .flush(PAGINA_CATALOGO);
  }

  async function selecionarEspecialidade(): Promise<void> {
    carregarCatalogo();
    await assentar();
    fireEvent.change(screen.getByLabelText(/especialidade/i), {
      target: { value: CARDIOLOGIA_ID },
    });
    await assentar();
  }

  function requisicaoBusca(paginaEsperada: number) {
    return httpMock.expectOne(
      (req) =>
        req.url === SessionPaths.buscaProfissionais &&
        req.params.get('pagina') === String(paginaEsperada),
    );
  }

  it('Deve_OferecerEspecialidadesDoCatalogo_QuandoPaginaCarregar', async () => {
    carregarCatalogo();
    await assentar();

    expect(
      await screen.findByRole('option', { name: 'Cardiologia' }),
    ).toBeTruthy();
  });

  it('Deve_PedirEspecialidadeAntesDeBuscar_QuandoNenhumaFoiEscolhida', async () => {
    carregarCatalogo();
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    await assentar();

    expect(
      await screen.findByText(/escolha uma especialidade para buscar/i),
    ).toBeTruthy();
    // verify() no afterEach trava o resto: nenhuma requisição de busca saiu.
  });

  it('Deve_ListarProfissionaisComLinkAoPerfil_QuandoBuscarPorEspecialidade', async () => {
    await selecionarEspecialidade();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    const requisicao = requisicaoBusca(1);
    expect(requisicao.request.params.get('especialidadeId')).toBe(CARDIOLOGIA_ID);
    requisicao.flush(paginaDeProfissionais([ITEM]));
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
    // Duas ocorrências: a opção do seletor e a especialidade no cartão do resultado.
    expect(screen.getAllByText('Cardiologia')).toHaveLength(2);
    expect(screen.getByText(/campo grande · centro/i)).toBeTruthy();
    // AC5: do cartão, o visitante abre a página pública do profissional livremente.
    const link = screen.getByRole('link', { name: /ver perfil de dra\. ana souza/i });
    expect(link.getAttribute('href')).toContain(`/profissionais/${PROFISSIONAL_ID}`);
  });

  it('Deve_EnviarCidadeOuRegiaoDigitada_QuandoUsuarioRefinaABusca', async () => {
    await selecionarEspecialidade();
    fireEvent.input(screen.getByLabelText(/cidade ou região/i), {
      target: { value: 'Campo Grande' },
    });
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    const requisicao = requisicaoBusca(1);
    expect(requisicao.request.params.get('localidade')).toBe('Campo Grande');
    requisicao.flush(paginaDeProfissionais([]));
    await assentar();
  });

  it('Deve_MostrarEstadoVazioComOrientacao_QuandoNenhumProfissionalForEncontrado', async () => {
    await selecionarEspecialidade();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    requisicaoBusca(1).flush(paginaDeProfissionais([]));
    await assentar();

    // AC6: vazio claro, com orientação para ajustar especialidade ou local.
    expect(
      await screen.findByText(/nenhum profissional encontrado/i),
    ).toBeTruthy();
    expect(
      screen.getByText(/ajuste a especialidade ou a cidade ou região/i),
    ).toBeTruthy();
  });

  it('Deve_MostrarErroComNovaTentativa_QuandoBuscaFalhar', async () => {
    await selecionarEspecialidade();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    requisicaoBusca(1).error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.getByText(/não foi possível buscar/i)).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    requisicaoBusca(1).flush(paginaDeProfissionais([ITEM]));
    await assentar();
    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
  });

  it('Deve_PaginarResultados_QuandoHouverProximaPagina', async () => {
    await selecionarEspecialidade();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    requisicaoBusca(1).flush(
      paginaDeProfissionais([ITEM], {
        totalRegistros: 11,
        totalPaginas: 2,
        temProximaPagina: true,
      }),
    );
    await assentar();
    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /próxima página/i }));
    requisicaoBusca(2).flush(
      paginaDeProfissionais([ITEM_DOIS], {
        pagina: 2,
        totalRegistros: 11,
        totalPaginas: 2,
        temPaginaAnterior: true,
      }),
    );
    await assentar();

    expect(await screen.findByText('Dr. Bruno Lima')).toBeTruthy();
    expect(screen.getByText(/página 2 de 2/i)).toBeTruthy();
  });

  it('Deve_MostrarErroComNovaTentativa_QuandoCatalogoDeEspecialidadesFalhar', async () => {
    httpMock
      .expectOne((req) =>
        req.urlWithParams.startsWith(`${SessionPaths.especialidades}?pagina=1`),
      )
      .error(new ProgressEvent('error'));
    await assentar();

    expect(
      await screen.findByText(/não foi possível carregar as especialidades/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    carregarCatalogo();
    await assentar();
    expect(
      await screen.findByRole('option', { name: 'Cardiologia' }),
    ).toBeTruthy();
  });

  // Refatoração UX/UI §7.1: o cartão mostra o selo de verificado (só
  // publicados entram na busca) e o próximo horário livre, quando existe.
  it('Deve_MostrarVerificadoEProximoHorario_QuandoProfissionalTemHorarioLivre', async () => {
    await selecionarEspecialidade();

    fireEvent.click(screen.getByRole('button', { name: /^buscar$/i }));
    requisicaoBusca(1).flush(paginaDeProfissionais([ITEM]));
    await assentar();

    httpMock
      .expectOne(
        `${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=1&tamanhoPagina=1`,
      )
      .flush({
        itens: [{ inicio: '2026-12-20T13:00:00Z', fim: '2026-12-20T13:30:00Z' }],
        pagina: 1,
        tamanhoPagina: 1,
        totalRegistros: 1,
        totalPaginas: 1,
        temProximaPagina: false,
        temPaginaAnterior: false,
      });
    await assentar();

    expect(await screen.findByText(/profissional verificado/i)).toBeTruthy();
    expect(screen.getByText(/próximo horário livre/i)).toBeTruthy();
    const diaEsperado = new Intl.DateTimeFormat('pt-BR', {
      weekday: 'short',
      day: '2-digit',
      month: 'short',
    }).format(new Date('2026-12-20T13:00:00Z'));
    expect(screen.getByText(new RegExp(diaEsperado.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')))).toBeTruthy();
  });
});
