import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { fireEvent, screen } from '@testing-library/dom';
import { render } from '@testing-library/angular/zoneless';
import { CentralNotificacoes } from './central-notificacoes';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionService,
} from '../../../core/auth/session.service';
import { SessionPaths } from '../../../core/auth/session-paths';
import { SessaoEmitida } from '../../../core/auth/models';

// HU-011 AC4 — central de notificações: mensagens do dono em ordem cronológica com lida/não
// lida, marcação individual e em lote, "mostrar mais" anexando páginas; erro oferece nova
// tentativa. Papel sem central (administrador) vê o aviso da área sem nenhuma chamada.

const USUARIO_ID = '3fa85f64-5717-4562-b3fc-2c963f66afa9';

const SESSAO_PACIENTE: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: USUARIO_ID,
    nome: 'Paciente Teste',
    email: 'paciente@exemplo.com',
    papel: 'paciente',
  },
};

const SESSAO_ADMIN: SessaoEmitida = {
  ...SESSAO_PACIENTE,
  usuario: { ...SESSAO_PACIENTE.usuario, papel: 'admin' },
};

const NOTIFICACAO_1 = {
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc1',
  evento: 'appointment_created',
  titulo: 'Consulta confirmada',
  corpo: 'Sua consulta com Dra. Ana Souza foi confirmada para segunda-feira, 15 de dezembro de 2026 às 08:00.',
  lida: false,
  quando: '2026-12-11T15:00:00Z',
  consultaId: '3fa85f64-5717-4562-b3fc-2c963f66afd1',
};

const NOTIFICACAO_2 = {
  ...NOTIFICACAO_1,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc2',
  evento: 'appointment_reminder',
  titulo: 'Lembrete de consulta',
  corpo: 'Lembrete: sua consulta com Dra. Ana Souza é em breve.',
  lida: true,
  quando: '2026-12-12T15:00:00Z',
};

const NOTIFICACAO_3 = {
  ...NOTIFICACAO_1,
  id: '3fa85f64-5717-4562-b3fc-2c963f66afc3',
  titulo: 'Consulta cancelada',
  corpo: 'A consulta marcada para segunda-feira foi cancelada.',
  lida: false,
  quando: '2026-12-10T15:00:00Z',
};

function pagina(
  itens: typeof NOTIFICACAO_1[],
  overrides: Partial<{ totalRegistros: number; temProximaPagina: boolean }> = {},
) {
  return {
    itens,
    pagina: 1,
    tamanhoPagina: 10,
    totalRegistros: overrides.totalRegistros ?? itens.length,
    totalPaginas: 1,
    temProximaPagina: overrides.temProximaPagina ?? false,
    temPaginaAnterior: false,
  };
}

/** Instante esperado na tela (Intl pt-BR, fuso de quem lê) — o vencimento efetivo da mensagem. */
function quandoEsperado(iso: string): string {
  const dia = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'short',
    day: '2-digit',
    month: 'short',
  }).format(new Date(iso));
  const hora = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(iso));
  return `${dia} · ${hora}`;
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function assentar(): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, 50));
}

describe('CentralNotificacoes', () => {
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  const urlPagina1 = `${SessionPaths.centralNotificacoes}?pagina=1&tamanhoPagina=10`;
  const urlPagina2 = `${SessionPaths.centralNotificacoes}?pagina=2&tamanhoPagina=10`;
  const urlMarcarLida = SessionPaths.marcarNotificacaoLida(NOTIFICACAO_1.id);

  beforeEach(async () => {
    await render(CentralNotificacoes, {
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
    httpMock
      .expectOne(SessionPaths.renew)
      .flush(
        { type: 'sessao-invalida', status: 401 },
        { status: 401, statusText: 'Unauthorized' },
      );
    await assentar();
  });

  afterEach(() => httpMock.verify());

  async function entrarComoPaciente(): Promise<void> {
    sessao.adoptSession(SESSAO_PACIENTE);
    await assentar();
  }

  it('Deve_ListarMensagensComLeitura_QuandoPacienteCarregarCentral', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([NOTIFICACAO_1, NOTIFICACAO_2]));
    await assentar();

    expect(await screen.findByText('Consulta confirmada')).toBeTruthy();
    expect(screen.getByText(NOTIFICACAO_1.corpo)).toBeTruthy();
    expect(screen.getByText(quandoEsperado(NOTIFICACAO_1.quando))).toBeTruthy();
    expect(screen.getByText('Lembrete de consulta')).toBeTruthy();
    // Lida/não lida sempre em texto (nunca só cor): a não lida oferece marcar; a lida, não.
    expect(screen.getByText('Não lida')).toBeTruthy();
    expect(screen.getByText('Lida')).toBeTruthy();
    expect(
      screen.getByRole('button', { name: /marcar como lida.*consulta confirmada/i }),
    ).toBeTruthy();
    expect(screen.queryByRole('button', { name: /marcar como lida.*lembrete/i })).toBeNull();
  });

  it('Deve_MostrarVazio_QuandoNenhumaMensagemExistir', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([], { totalRegistros: 0 }));
    await assentar();

    expect(await screen.findByText(/ainda não tem mensagens/i)).toBeTruthy();
    expect(screen.getByRole('link', { name: /voltar para a minha conta/i })).toBeTruthy();
  });

  it('Deve_MostrarErroENovaTentativa_QuandoCargaFalhar', async () => {
    await entrarComoPaciente();
    httpMock
      .expectOne(urlPagina1)
      .flush({ detail: 'falha' }, { status: 0, statusText: 'Unknown Error' });
    await assentar();

    expect(await screen.findByText(/não foi possível carregar/i)).toBeTruthy();
    fireEvent.click(screen.getByRole('button', { name: /tentar novamente/i }));
    httpMock.expectOne(urlPagina1).flush(pagina([NOTIFICACAO_1]));
    await assentar();

    expect(await screen.findByText('Consulta confirmada')).toBeTruthy();
  });

  it('Deve_MarcarComoLida_QuandoBotaoDaMensagemForClicado', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([NOTIFICACAO_1]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /marcar como lida.*consulta confirmada/i }),
    );
    httpMock
      .expectOne(urlMarcarLida)
      .flush({ ...NOTIFICACAO_1, lida: true });
    await assentar();

    expect(await screen.findByText('Lida')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /marcar como lida/i })).toBeNull();
  });

  it('Deve_MarcarTodasComoLidas_QuandoBotaoEmLoteForClicado', async () => {
    await entrarComoPaciente();
    httpMock.expectOne(urlPagina1).flush(pagina([NOTIFICACAO_1, NOTIFICACAO_3]));
    await assentar();

    fireEvent.click(
      await screen.findByRole('button', { name: /marcar todas como lidas/i }),
    );
    httpMock
      .expectOne(SessionPaths.marcarTodasNotificacoesLidas)
      .flush({ marcadas: 2 });
    await assentar();

    expect(await screen.findByText(/2 mensagens marcadas como lidas/i)).toBeTruthy();
    expect(screen.getAllByText('Lida')).toHaveLength(2);
    expect(screen.queryByRole('button', { name: /marcar todas/i })).toBeNull();
  });

  it('Deve_AnexarProximaPagina_QuandoMostrarMaisForClicado', async () => {
    await entrarComoPaciente();
    httpMock
      .expectOne(urlPagina1)
      .flush(pagina([NOTIFICACAO_1], { totalRegistros: 2, temProximaPagina: true }));
    await assentar();

    fireEvent.click(await screen.findByRole('button', { name: /mostrar mais mensagens/i }));
    const pagina2 = pagina([NOTIFICACAO_3]);
    httpMock.expectOne(urlPagina2).flush({ ...pagina2, pagina: 2 });
    await assentar();

    expect(await screen.findByText('Consulta confirmada')).toBeTruthy();
    expect(screen.getByText('Consulta cancelada')).toBeTruthy();
  });

  it('Deve_MostrarAvisoDaAreaSemChamarApi_QuandoAdministradorAbrirCentral', async () => {
    sessao.adoptSession(SESSAO_ADMIN);
    await assentar();

    expect(
      await screen.findByRole('heading', { name: /central de notificações/i }),
    ).toBeTruthy();
    expect(screen.getByText(/área do paciente e do profissional/i)).toBeTruthy();
    httpMock.expectNone(SessionPaths.centralNotificacoes);
  });
});
