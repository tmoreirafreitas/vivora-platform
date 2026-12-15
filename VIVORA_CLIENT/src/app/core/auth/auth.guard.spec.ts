import { TestBed } from '@angular/core/testing';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { Router, UrlTree } from '@angular/router';
import {
  ActivatedRouteSnapshot,
  RouterStateSnapshot,
} from '@angular/router';
import {
  SESSION_BRIDGE,
  SessionBridge,
} from './session.service';
import { authGuard } from './auth.guard';
import { SessionPaths } from './session-paths';
import { SessaoEmitida } from './models';

// Guard da área autenticada (HU-002): espera o arranque terminar (F5 não mostra
// a área para quem não tem sessão) e redireciona anônimo para /acesso.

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

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function chamarGuard(): Promise<boolean | UrlTree> {
  // O guard é async — o cast reflete o contrato real da função.
  return TestBed.runInInjectionContext(() =>
    authGuard({} as ActivatedRouteSnapshot, {
      url: '/minha-conta',
    } as RouterStateSnapshot),
  ) as Promise<boolean | UrlTree>;
}

describe('authGuard', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Deve_LiberarRotaProtegida_Quando_A_SessaoFor_Restaurada', async () => {
    const liberacao = chamarGuard();

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    requisicao.flush(SESSAO);

    await expect(liberacao).resolves.toBe(true);
  });

  it('Deve_RedirecionarParaAcesso_Quando_NaoHouver_Sessao', async () => {
    const liberacao = chamarGuard();

    const requisicao = httpMock.expectOne(SessionPaths.renew);
    requisicao.flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    );

    const resultado = await liberacao;
    const url = TestBed.inject(Router).serializeUrl(resultado as UrlTree);
    expect(url).toBe('/acesso');
  });
});
