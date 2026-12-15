import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SESSION_BRIDGE, SessionBridge } from './session.service';
import { SessionService } from './session.service';
import { authInterceptor } from './auth.interceptor';
import { SessaoEmitida } from './models';

// D11: o access JWT vive só em memória (Signals); o interceptor é o único lugar
// que o anexa às requisições da API. Cookie nunca é enviado manualmente — é do
// navegador (HttpOnly).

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

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let sessao: SessionService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: SESSION_BRIDGE, useValue: ponteInerte },
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    sessao = TestBed.inject(SessionService);
  });

  afterEach(() => httpMock.verify());

  it('Deve_AnexarAuthorization_Quando_A_SessaoTem_AccessToken', () => {
    sessao.adoptSession(SESSAO);
    http.get('/api/qualquer').subscribe();

    const requisicao = httpMock.expectOne('/api/qualquer');
    expect(requisicao.request.headers.get('Authorization')).toBe(
      'Bearer jwt-de-acesso',
    );
    requisicao.flush({});
  });

  it('Deve_NaoAnexarAuthorization_Quando_NaoHouver_Sessao', () => {
    http.get('/api/qualquer').subscribe();

    const requisicao = httpMock.expectOne('/api/qualquer');
    expect(requisicao.request.headers.has('Authorization')).toBe(false);
    requisicao.flush({});
  });

  it('Deve_NaoAnexarAuthorization_Quando_A_RequisicaoNaoFor_DaApi', () => {
    sessao.adoptSession(SESSAO);
    http.get('/assets/recurso.json').subscribe();

    const requisicao = httpMock.expectOne('/assets/recurso.json');
    expect(requisicao.request.headers.has('Authorization')).toBe(false);
    requisicao.flush({});
  });
});
