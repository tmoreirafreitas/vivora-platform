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
import { SESSION_BRIDGE, SessionBridge } from './session.service';
import { adminGuard } from './admin.guard';
import { SessionPaths } from './session-paths';
import { SessaoEmitida } from './models';

// Guard da fila de validação (HU-005 AC6): só o papel admin entra; autenticado de
// outro papel volta para a própria área e anônimo vai ao acesso — o backend segue
// sendo a autoridade (403 nas rotas), o guard só não mostra a tela a quem não é admin.

function sessaoComPapel(papel: string): SessaoEmitida {
  return {
    accessToken: 'jwt-de-acesso',
    tokenType: 'Bearer',
    expiresIn: 900,
    usuario: {
      id: '3fa85f64-5717-4562-b3fc-2c963f66afa6',
      nome: 'Usuária Teste',
      email: 'usuario@exemplo.com',
      papel,
    },
  };
}

const ponteInerte: SessionBridge = {
  post: () => undefined,
  subscribe: () => undefined,
  withLock: (fn) => fn(),
};

function chamarGuard(): Promise<boolean | UrlTree> {
  return TestBed.runInInjectionContext(() =>
    adminGuard({} as ActivatedRouteSnapshot, {
      url: '/administracao/validacao-de-profissionais',
    } as RouterStateSnapshot),
  ) as Promise<boolean | UrlTree>;
}

describe('adminGuard', () => {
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

  it('Deve_LiberarFila_QuandoSessaoForDeAdministrador', async () => {
    const liberacao = chamarGuard();

    httpMock.expectOne(SessionPaths.renew).flush(sessaoComPapel('admin'));

    await expect(liberacao).resolves.toBe(true);
  });

  it('Deve_RedirecionarParaMinhaConta_QuandoPapelNaoForAdmin', async () => {
    const liberacao = chamarGuard();

    httpMock.expectOne(SessionPaths.renew).flush(sessaoComPapel('profissional'));

    const resultado = await liberacao;
    const url = TestBed.inject(Router).serializeUrl(resultado as UrlTree);
    expect(url).toBe('/minha-conta');
  });

  it('Deve_RedirecionarParaAcesso_QuandoNaoHouverSessao', async () => {
    const liberacao = chamarGuard();

    httpMock.expectOne(SessionPaths.renew).flush(
      { type: 'sessao-invalida', status: 401 },
      { status: 401, statusText: 'Unauthorized' },
    );

    const resultado = await liberacao;
    const url = TestBed.inject(Router).serializeUrl(resultado as UrlTree);
    expect(url).toBe('/acesso');
  });
});
