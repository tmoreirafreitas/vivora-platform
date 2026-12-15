import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { traceparentInterceptor } from './traceparent.interceptor';

// Formato W3C traceparent (ADR-0010): versão "-" trace-id(32 hex) "-"
// parent-id(16 hex) "-" flags(2 hex).
const FORMATO_TRACEPARENT =
  /^[0-9a-f]{2}-[0-9a-f]{32}-[0-9a-f]{16}-[0-9a-f]{2}$/;

describe('traceparentInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([traceparentInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('Deve_Gerar_HeaderTraceparent_Quando_Requisicao_Nao_Tiver_Tracing', () => {
    http.get('/api/health').subscribe();

    const requisicao = httpMock.expectOne('/api/health');
    const traceparent = requisicao.request.headers.get('traceparent');

    expect(traceparent).toMatch(FORMATO_TRACEPARENT);
    expect(traceparent?.slice(0, 2)).toBe('00');
    requisicao.flush({});
  });

  // Refatoração UX/UI (Mapa/Leaflet): chamada externa (geocodificador do
  // mapa) não recebe o header nosso — correlação é com o backend do VIVORA,
  // e header customizado dispararia preflight CORS sem necessidade.
  it('Deve_NaoAnexarTraceparent_Quando_RequisicaoForExternaAAPI', () => {
    http.get('https://nominatim.openstreetmap.org/search?q=x').subscribe();

    const requisicao = httpMock.expectOne((req) =>
      req.url.includes('nominatim.openstreetmap.org'),
    );
    expect(requisicao.request.headers.has('traceparent')).toBe(false);
    requisicao.flush([]);
  });

  it('Deve_Propagar_HeaderTraceparent_Quando_Requisicao_Ja_Tiver_Tracing', () => {
    const existente =
      '00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01';
    http
      .get('/api/health', { headers: { traceparent: existente } })
      .subscribe();

    const requisicao = httpMock.expectOne('/api/health');

    expect(requisicao.request.headers.get('traceparent')).toBe(existente);
    requisicao.flush({});
  });

  it('Deve_Gerar_TracingDistinto_Por_Requisicao_Quando_Nao_Houver_Tracing', () => {
    http.get('/api/health').subscribe();
    http.get('/api/outra').subscribe();

    const primeira = httpMock.expectOne('/api/health');
    const segunda = httpMock.expectOne('/api/outra');

    const primeiraTraceparent = primeira.request.headers.get('traceparent');
    const segundaTraceparent = segunda.request.headers.get('traceparent');

    expect(segundaTraceparent).toMatch(FORMATO_TRACEPARENT);
    expect(segundaTraceparent).not.toBe(primeiraTraceparent);
    primeira.flush({});
    segunda.flush({});
  });
});
