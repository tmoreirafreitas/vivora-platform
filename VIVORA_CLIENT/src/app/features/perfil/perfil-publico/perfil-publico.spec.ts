import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRoute,
  convertToParamMap,
  provideRouter,
} from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { of } from 'rxjs';
import { PerfilPublico } from './perfil-publico';
import {
  SESSION_BRIDGE,
  SessionBridge,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-004 AC2/AC3 — a visão pública do profissional: quem abre (paciente ou visitante,
// sem sessão) vê nome, especialidades e local do perfil publicado; não publicado sai
// como não encontrado; falha de conexão oferece nova tentativa.

const PROFISSIONAL_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa6';
const CARDIOLOGIA_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa8';

const PERFIL_PUBLICO = {
  nome: 'Dra. Ana Souza',
  especialidades: [
    { id: CARDIOLOGIA_ID, codigo: 'cardiology', nome: 'Cardiologia' },
  ],
  local: {
    endereco: 'Rua das Flores, 100',
    cidade: 'Campo Grande',
    regiao: 'Centro',
  },
};

// HU-008: publicado, a página carrega também os horários livres (seção própria
// drenada aqui — o comportamento dela é coberto em horarios-livres.spec).
const HORARIOS_VAZIO = {
  itens: [],
  pagina: 1,
  tamanhoPagina: 10,
  totalRegistros: 0,
  totalPaginas: 0,
  temProximaPagina: false,
  temPaginaAnterior: false,
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

async function atenderArranque(): Promise<void> {
  // A casca (AppShell) ancora o arranque da sessão no app real; renderizada
  // sozinha, a página pública não dispara renovação — caminho do visitante.
  await assentar();
}

function atenderRenovacaoPendente(httpMock: HttpTestingController): void {
  // O HorariosLivres filho ancora a renovação ao montar; sem sessão, ela
  // falha e a seção segue como visitante (nenhuma requisição fica aberta).
  httpMock.match(SessionPaths.renew).forEach((requisicao) =>
    requisicao.flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    ),
  );
}

describe('PerfilPublico', () => {
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await render(PerfilPublico, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: PROFISSIONAL_ID })),
          },
        },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    await atenderArranque();
  });

  afterEach(() => httpMock.verify());

  it('Deve_MostrarPerfilPublico_QuandoProfissionalEstaPublicado', async () => {
    httpMock.expectOne(SessionPaths.perfilPublico(PROFISSIONAL_ID)).flush(PERFIL_PUBLICO);
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=1&tamanhoPagina=10`)
      .flush(HORARIOS_VAZIO);
    atenderRenovacaoPendente(httpMock);
    await assentar();

    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
    expect(screen.getByText('Cardiologia')).toBeTruthy();
    expect(screen.getByText(/campo grande · centro/i)).toBeTruthy();
    // Refatoração UX/UI §7.2: o endereço completo fica na expansão do local.
    expect(screen.queryByText(/rua das flores, 100/i)).toBeNull();
    fireEvent.click(
      screen.getByRole('button', { name: /ver endereço completo/i }),
    );
    await assentar();
    expect(await screen.findByText(/rua das flores, 100/i)).toBeTruthy();
    httpMock
      .expectOne((req) => req.url.includes('nominatim.openstreetmap.org'))
      .flush([]);
    await assentar();
    // AC2: nenhum dado pessoal do cadastro atravessa a visão pública.
    expect(screen.queryByText(/ana@exemplo\.com/i)).toBeNull();
    expect(screen.queryByText(/123456-ms/i)).toBeNull();
  });

  // Refatoração UX/UI §7.2 + decisão Leaflet: expandir o endereço busca a
  // coordenada do endereço público no Nominatim/OSM e monta o mapa; sem
  // coordenadas no contrato, qualquer falha vira aviso honesto (o endereço
  // continua visível em texto).
  it('Deve_BuscarCoordenadasDoEndereco_QuandoLocalEhExpandido', async () => {
    httpMock.expectOne(SessionPaths.perfilPublico(PROFISSIONAL_ID)).flush(PERFIL_PUBLICO);
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=1&tamanhoPagina=10`)
      .flush(HORARIOS_VAZIO);
    atenderRenovacaoPendente(httpMock);
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /ver endereço completo/i }),
    );
    await assentar();

    const buscaMapa = httpMock.expectOne((requisicao) =>
      requisicao.url.includes('nominatim.openstreetmap.org'),
    );
    expect(buscaMapa.request.params.get('q')).toContain('Rua das Flores, 100');
    buscaMapa.flush([{ lat: '-20.4697', lon: '-54.6201', display_name: 'Rua das Flores' }]);
    await assentar();

    expect(screen.getByText(/rua das flores, 100/i)).toBeTruthy();
    const mapaRenderizado = document.querySelector('.leaflet-container') !== null;
    const fallbackHonesto =
      screen.queryByText(/não foi possível carregar o mapa/i) !== null;
    expect(mapaRenderizado || fallbackHonesto).toBeTruthy();
  });

  it('Deve_MostrarNaoEncontrado_QuandoPerfilNaoEstaPublicado', async () => {
    httpMock
      .expectOne(SessionPaths.perfilPublico(PROFISSIONAL_ID))
      .flush(
        {
          type: 'perfil-nao-encontrado',
          title: 'Não encontrado',
          status: 404,
          detail: 'Perfil não encontrado.',
          errors: [],
        },
        { status: 404, statusText: 'Not Found' },
      );
    await assentar();

    expect(await screen.findByText(/perfil não encontrado/i)).toBeTruthy();
    expect(screen.queryByText('Dra. Ana Souza')).toBeNull();
  });

  it('Deve_PermitirNovaTentativa_QuandoConexaoFalhar', async () => {
    httpMock
      .expectOne(SessionPaths.perfilPublico(PROFISSIONAL_ID))
      .error(new ProgressEvent('error'));
    await assentar();

    expect(await screen.findByRole('alert')).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();

    httpMock.expectOne(SessionPaths.perfilPublico(PROFISSIONAL_ID)).flush(PERFIL_PUBLICO);
    await assentar();
    httpMock
      .expectOne(`${SessionPaths.horariosLivres(PROFISSIONAL_ID)}?pagina=1&tamanhoPagina=10`)
      .flush(HORARIOS_VAZIO);
    atenderRenovacaoPendente(httpMock);
    await assentar();
    expect(await screen.findByText('Dra. Ana Souza')).toBeTruthy();
  });
});
