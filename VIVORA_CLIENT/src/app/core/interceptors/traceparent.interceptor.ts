import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { API_URL } from '../config/api-url.token';

// ADR-0010 / Premissa VI: toda requisição à API do VIVORA sai com
// `traceparent` (W3C) para correlacionar a ação do usuário até o log do
// backend. Fora do prefixo da API (ex.: o geocodificador do mapa), nada é
// anexado — a correlação é com o nosso backend, e header customizado
// dispararia preflight CORS em serviços de terceiros.
const VERSAO_W3C = '00';
const FLAGS_AMOSTRADA = '01';

export const traceparentInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(inject(API_URL))) {
    return next(req);
  }
  if (req.headers.has('traceparent')) {
    return next(req);
  }

  return next(req.clone({ setHeaders: { traceparent: gerarTraceparent() } }));
};

function gerarTraceparent(): string {
  return [VERSAO_W3C, hexAleatorio(16), hexAleatorio(8), FLAGS_AMOSTRADA].join(
    '-',
  );
}

function hexAleatorio(quantidadeDeBytes: number): string {
  const bytes = new Uint8Array(quantidadeDeBytes);
  crypto.getRandomValues(bytes);
  return Array.from(bytes, (byte) =>
    byte.toString(16).padStart(2, '0'),
  ).join('');
}
