import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { ValidacaoProfissionais } from './validacao-profissionais';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-005 AC1/AC2/AC3/AC6: a fila do administrador lista os pendentes com os dados
// declarados (do envio mais antigo ao mais recente, paginada); aprovar publica e tira o
// item da fila; rejeitar exige motivo visível e o motivo vai ao profissional. A tela só
// existe para o papel admin — o backend é a autoridade (403 tratado como acesso negado).

const SESSAO_ADMIN: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
    nome: 'Administradora do Sistema',
    email: 'admin@vivora.test',
    papel: 'admin',
  },
};

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

function pagina(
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

const ITEM_UM = {
  profissionalId: 'c5bff5dc-0000-7000-8000-000000000001',
  nome: 'Dra. Ana Souza',
  email: 'ana@exemplo.com',
  nomeConselho: 'CRM',
  registroConselho: '123456-MS',
  enviadoEm: '2026-12-09T15:00:00Z',
  totalReenvios: 0,
  especialidades: ['Cardiologia'],
};

const ITEM_DOIS = {
  profissionalId: 'c5bff5dc-0000-7000-8000-000000000002',
  nome: 'Dr. Bruno Lima',
  email: 'bruno@exemplo.com',
  nomeConselho: 'CRP',
  registroConselho: '06/987654',
  enviadoEm: '2026-12-10T15:00:00Z',
  totalReenvios: 2,
  especialidades: ['Psicologia'],
};

describe('ValidacaoProfissionais', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(async () => {
    await render(ValidacaoProfissionais, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);

    // A casca (AppShell) ancora o arranque no app real; sozinha, a tela não
    // dispara renovação — os testes assumem a sessão via adoptSession.
  });

  afterEach(() => httpMock.verify());

  async function abrirFila(): Promise<void> {
    sessao.adoptSession(SESSAO_ADMIN);
    await assentar();
  }

  function requisicaoDaFila(paginaEsperada: number) {
    return httpMock.expectOne(
      (req) =>
        req.url === SessionPaths.filaValidacao &&
        req.params.get('pagina') === String(paginaEsperada),
    );
  }

  it('Deve_ListarPendentesComDadosDeclarados_QuandoAdminAbreAFila', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM, ITEM_DOIS]));
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /dra\. ana souza/i }),
    ).toBeTruthy();
    expect(screen.getByText(/ana@exemplo\.com/)).toBeTruthy();
    expect(screen.getByText(/crm 123456-ms/i)).toBeTruthy();
    expect(screen.getByText(/cardiologia/i)).toBeTruthy();
    expect(screen.getByText(/enviado em 09\/12\/2026/i)).toBeTruthy();
    expect(screen.getByText(/dr\. bruno lima/i)).toBeTruthy();
    expect(screen.getByText(/2 reenvios/i)).toBeTruthy();
    expect(screen.queryByText(/1 reenvio/i)).toBeNull();
  });

  it('Deve_MostrarEstadoVazio_QuandoNaoHaCadastrosPendentes', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([]));
    await assentar();

    expect(
      await screen.findByText(/nenhum cadastro aguardando validação/i),
    ).toBeTruthy();
  });

  it('Deve_MostrarErroComNovaTentativa_QuandoCarregamentoDaFilaFalha', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(
      { type: 'falha-interna', status: 500 },
      { status: 500, statusText: 'Internal Server Error' },
    );
    await assentar();

    expect(
      await screen.findByText(/não foi possível carregar a fila/i),
    ).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    await assentar();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /dra\. ana souza/i }),
    ).toBeTruthy();
  });

  it('Deve_AprovarCadastro_QuandoAdminConfirmaAAprovacao', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /aprovar cadastro/i }),
    );
    await assentar();

    const aprovacao = httpMock.expectOne(
      SessionPaths.aprovarCredenciamento(ITEM_UM.profissionalId),
    );
    expect(aprovacao.request.method).toBe('POST');
    aprovacao.flush({
      statusCredenciamento: 'approved',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: ITEM_UM.enviadoEm,
      motivoRejeicao: null,
    });
    await assentar();

    // A fila recarrega sem o item aprovado e confirma a ação pelo nome.
    requisicaoDaFila(1).flush(pagina([]));
    await assentar();

    expect(
      await screen.findByText(/cadastro de dra\. ana souza aprovado/i),
    ).toBeTruthy();
    expect(
      screen.queryByRole('heading', { name: /dra\. ana souza/i }),
    ).toBeNull();
  });

  it('Deve_RejeitarCadastroComMotivo_QuandoAdminConfirmaARejeicao', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /rejeitar cadastro/i }),
    );
    await assentar();

    const campo = await screen.findByLabelText(/motivo da rejeição/i);
    fireEvent.input(campo, { target: { value: 'Registro não localizado no conselho.' } });
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /confirmar rejeição/i }));
    await assentar();

    const rejeicao = httpMock.expectOne(
      SessionPaths.rejeitarCredenciamento(ITEM_UM.profissionalId),
    );
    expect(rejeicao.request.method).toBe('POST');
    expect(rejeicao.request.body).toEqual({
      motivo: 'Registro não localizado no conselho.',
    });
    rejeicao.flush({
      statusCredenciamento: 'rejected',
      nomeConselho: 'CRM',
      registroConselho: '123456-MS',
      enviadoEm: ITEM_UM.enviadoEm,
      motivoRejeicao: 'Registro não localizado no conselho.',
    });
    await assentar();

    requisicaoDaFila(1).flush(pagina([]));
    await assentar();

    expect(
      await screen.findByText(/cadastro de dra\. ana souza rejeitado/i),
    ).toBeTruthy();
  });

  it('Deve_ImpedirRejeicaoSemMotivo_QuandoCampoFicaVazio', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /rejeitar cadastro/i }),
    );
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /confirmar rejeição/i }),
    );
    await assentar();

    expect(
      await screen.findByText(/informe o motivo da rejeição/i),
    ).toBeTruthy();
    // Nenhuma rejeição sai sem motivo (o afterEach verifica requisições pendentes).
    httpMock.expectNone(SessionPaths.rejeitarCredenciamento(ITEM_UM.profissionalId));
  });

  it('Deve_ExibirErroTipado_QuandoCadastroJaFoiAnalisadoPorOutroAdmin', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /aprovar cadastro/i }),
    );
    await assentar();

    httpMock
      .expectOne(SessionPaths.aprovarCredenciamento(ITEM_UM.profissionalId))
      .flush(
        {
          type: 'credenciamento-nao-pendente',
          title: 'Conflito',
          status: 409,
          detail: 'Este credenciamento não está pendente de análise.',
          errors: [],
        },
        { status: 409, statusText: 'Conflict' },
      );
    await assentar();

    expect(
      await screen.findByText(/não está pendente de análise/i),
    ).toBeTruthy();

    // O item já analisado sai da fila na recarga — o estado verdadeiro volta à tela.
    requisicaoDaFila(1).flush(pagina([]));
    await assentar();
    expect(
      screen.queryByRole('heading', { name: /dra\. ana souza/i }),
    ).toBeNull();
  });

  it('Deve_MostrarAcessoNegado_QuandoFilaRespondeProibido', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(
      {
        type: 'about:blank',
        title: 'Forbidden',
        status: 403,
        detail: 'Forbidden',
        errors: [],
      },
      { status: 403, statusText: 'Forbidden' },
    );
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /acesso restrito à administração/i }),
    ).toBeTruthy();
  });

  it('Deve_ExibirErroGenerico_QuandoAnaliseFalhaPorRede', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /aprovar cadastro/i }),
    );
    await assentar();

    httpMock
      .expectOne(SessionPaths.aprovarCredenciamento(ITEM_UM.profissionalId))
      .flush(
        {},
        { status: 500, statusText: 'Internal Server Error' },
      );
    await assentar();

    expect(
      await screen.findByText(/não foi possível concluir a análise de dra\. ana souza/i),
    ).toBeTruthy();
  });

  it('Deve_ImpedirRejeicao_QuandoMotivoExcedeQuinhentosCaracteres', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /rejeitar cadastro/i }),
    );
    await assentar();

    const campo = await screen.findByLabelText(/motivo da rejeição/i);
    fireEvent.input(campo, { target: { value: 'a'.repeat(501) } });
    await assentar();

    fireEvent.click(
      screen.getByRole('button', { name: /confirmar rejeição/i }),
    );
    await assentar();

    expect(
      await screen.findByText(/no máximo 500 caracteres/i),
    ).toBeTruthy();
    httpMock.expectNone(SessionPaths.rejeitarCredenciamento(ITEM_UM.profissionalId));
  });

  it('Deve_VoltarParaUltimaPaginaValida_QuandoPaginaAtualEsvaziaAposAnalise', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(
      pagina([ITEM_UM], {
        pagina: 1,
        totalRegistros: 2,
        totalPaginas: 2,
        temProximaPagina: true,
      }),
    );
    await assentar();

    fireEvent.click(screen.getByRole('button', { name: /próxima página/i }));
    await assentar();
    requisicaoDaFila(2).flush(
      pagina([ITEM_DOIS], {
        pagina: 2,
        totalRegistros: 2,
        totalPaginas: 2,
        temPaginaAnterior: true,
      }),
    );
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /aprovar cadastro/i }),
    );
    await assentar();
    httpMock
      .expectOne(SessionPaths.aprovarCredenciamento(ITEM_DOIS.profissionalId))
      .flush({
        statusCredenciamento: 'approved',
        nomeConselho: 'CRP',
        registroConselho: '06/987654',
        enviadoEm: ITEM_DOIS.enviadoEm,
        motivoRejeicao: null,
      });
    await assentar();

    // A página 2 esvaziou: a tela volta sozinha para a página 1 (última válida).
    requisicaoDaFila(2).flush(
      pagina([], {
        pagina: 2,
        totalRegistros: 1,
        totalPaginas: 1,
        temPaginaAnterior: true,
      }),
    );
    await assentar();
    requisicaoDaFila(1).flush(pagina([ITEM_UM]));
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /dra\. ana souza/i }),
    ).toBeTruthy();
    expect(screen.queryByText(/página 2 de/i)).toBeNull();
  });

  it('Deve_AvancarParaProximaPagina_QuandoAdminPedeMaisItens', async () => {
    await abrirFila();
    requisicaoDaFila(1).flush(
      pagina([ITEM_UM], {
        pagina: 1,
        totalRegistros: 2,
        totalPaginas: 2,
        temProximaPagina: true,
      }),
    );
    await assentar();

    expect(screen.getByText(/página 1 de 2/i)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /próxima página/i }));
    await assentar();

    requisicaoDaFila(2).flush(
      pagina([ITEM_DOIS], {
        pagina: 2,
        totalRegistros: 2,
        totalPaginas: 2,
        temPaginaAnterior: true,
      }),
    );
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /dr\. bruno lima/i }),
    ).toBeTruthy();
    expect(screen.getByText(/página 2 de 2/i)).toBeTruthy();
  });
});
