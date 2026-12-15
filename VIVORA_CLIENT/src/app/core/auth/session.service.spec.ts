import { TestBed } from '@angular/core/testing';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import {
  SESSION_BRIDGE,
  SessionBridge,
  SessionMessage,
  SessionService,
} from './session.service';
import { SessaoEmitida } from './models';
import { SessionPaths } from './session-paths';

// HU-002 (D11/SEG-A04–A10): a sessão vive só em Signals na memória; o cookie
// HttpOnly dirige a renovação no arranque; uma única renovação em voo por aba
// e coordenação entre abas pela ponte (nunca localStorage/URL).

const SESSAO: SessaoEmitida = {
  accessToken: 'jwt-de-acesso',
  tokenType: 'Bearer',
  expiresIn: 900,
  usuario: {
    id: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
    nome: 'Helena Vilela',
    email: 'helena@exemplo.com',
    papel: 'paciente',
  },
};

class FakeSessionBridge implements SessionBridge {
  readonly publicadas: SessionMessage[] = [];
  private ouvintes: ((mensagem: SessionMessage) => void)[] = [];

  post(mensagem: SessionMessage): void {
    this.publicadas.push(mensagem);
  }

  subscribe(ouvinte: (mensagem: SessionMessage) => void): void {
    this.ouvintes.push(ouvinte);
  }

  withLock<T>(fn: () => Promise<T>): Promise<T> {
    return fn();
  }

  receberDeOutraAba(mensagem: SessionMessage): void {
    for (const ouvinte of this.ouvintes) {
      ouvinte(mensagem);
    }
  }
}

describe('SessionService', () => {
  let service: SessionService;
  let httpMock: HttpTestingController;
  let ponte: FakeSessionBridge;

  beforeEach(() => {
    ponte = new FakeSessionBridge();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SESSION_BRIDGE, useValue: ponte },
      ],
    });
    service = TestBed.inject(SessionService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Deve_RestaurarSessao_Quando_ArranqueRenova_Com_CookieValido', async () => {
    const promessa = service.bootstrap();

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.headers.get('X-Vivora-CSRF')).toBeTruthy();
    requisicao.flush(SESSAO);

    await promessa;
    expect(service.state()).toBe('authenticated');
    expect(service.user()?.nome).toBe('Helena Vilela');
    expect(service.accessToken()).toBe('jwt-de-acesso');
  });

  it('Deve_FicarAnonimo_Quando_ArranqueNaoEncontra_SessaoAtiva', async () => {    const promessa = service.bootstrap();

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    requisicao.flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    );

    await promessa;
    expect(service.state()).toBe('anonymous');
    expect(service.user()).toBeNull();
    expect(service.accessToken()).toBeNull();
  });

  it('Deve_ManterSessaoAssumida_Quando_A_RenovacaoDoArranqueFalhar_DepoisDo_Login', async () => {
    // Corrida real: um login conclui enquanto a renovação do arranque ainda
    // está em voo — a renovação falha mas não pode descartar a sessão que o
    // login acabou de assumir.
    const promessa = service.bootstrap();
    service.adoptSession(SESSAO);

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    requisicao.flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    );

    await promessa;
    expect(service.state()).toBe('authenticated');
    expect(service.accessToken()).toBe('jwt-de-acesso');
  });

  it('Deve_ExecutarUmaUnicaRenovacao_Quando_O_ArranqueFor_PedidoDuasVezes', async () => {
    const primeira = service.bootstrap();
    const segunda = service.bootstrap();

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    requisicao.flush(SESSAO);

    await Promise.all([primeira, segunda]);
    expect(service.state()).toBe('authenticated');
  });

  it('Deve_AssumirSessao_Quando_O_LoginFor_Aceito', async () => {
    const promessa = service.login('helena@exemplo.com', 'senha-forte-123');

    const requisicao = httpMock.expectOne(SessionPaths.sessions);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({
      email: 'helena@exemplo.com',
      senha: 'senha-forte-123',
    });
    requisicao.flush(SESSAO);

    await promessa;
    expect(service.state()).toBe('authenticated');
    expect(service.accessToken()).toBe('jwt-de-acesso');
  });

  it('Deve_RevogarSessaoNoServidor_Quando_LogoutFor_Pedido', async () => {
    service.adoptSession(SESSAO);

    const promessa = service.logout();
    const requisicao = httpMock.expectOne(SessionPaths.logout);
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.headers.get('X-Vivora-CSRF')).toBeTruthy();
    requisicao.flush(null);

    await promessa;
    expect(service.state()).toBe('anonymous');
    expect(service.user()).toBeNull();
    expect(service.accessToken()).toBeNull();
  });

  it('Deve_DescartarEstadoLocal_Quando_A_RevogacaoFalhar', async () => {
    service.adoptSession(SESSAO);

    const promessa = service.logout();
    const requisicao = httpMock.expectOne(SessionPaths.logout);
    requisicao.flush(
      { type: 'falha-tecnica', status: 500 },
      { status: 500, statusText: 'Server Error' },
    );

    await promessa;
    expect(service.state()).toBe('anonymous');
    expect(service.accessToken()).toBeNull();
  });

  it('Deve_DifundirSessaoNova_Quando_O_LoginFor_Confirmado', async () => {
    const promessa = service.login('helena@exemplo.com', 'senha-forte-123');
    httpMock.expectOne(SessionPaths.sessions).flush(SESSAO);
    await promessa;

    expect(ponte.publicadas).toContainEqual({
      kind: 'session',
      session: SESSAO,
    });
  });

  it('Deve_AdotarSessaoDeOutraAba_Quando_A_PonteReceber_SessaoRenovada', () => {
    ponte.receberDeOutraAba({ kind: 'session', session: SESSAO });

    expect(service.state()).toBe('authenticated');
    expect(service.accessToken()).toBe('jwt-de-acesso');
  });

  it('Deve_DerrubarSessaoDeOutraAba_Quando_A_PonteReceber_AvisoDeLogout', () => {
    service.adoptSession(SESSAO);
    ponte.receberDeOutraAba({ kind: 'cleared' });

    expect(service.state()).toBe('anonymous');
    expect(service.accessToken()).toBeNull();
  });
});
