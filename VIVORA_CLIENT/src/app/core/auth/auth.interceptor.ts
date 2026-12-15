import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { API_URL } from '../config/api-url.token';
import { SessionService } from './session.service';

// D11: o access token mora só em Signals; este é o ÚNICO lugar que o anexa às
// requisições da API (nunca em query-string — SEG-L06). Requisições fora do
// prefixo da API (assets) ficam intactas. O refresh é cookie HttpOnly — o
// navegador o envia sozinho; script nenhum o lê ou anexa (SEG-A06).

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(inject(API_URL))) {
    return next(req);
  }

  const accessToken = inject(SessionService).accessToken();
  if (!accessToken) {
    return next(req);
  }

  return next(
    req.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } }),
  );
};
