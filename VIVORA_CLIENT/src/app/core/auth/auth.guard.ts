import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionService } from './session.service';

// Área autenticada: o guard ÂNCORA no arranque (bootstrap é idempotente e
// single-flight) — durante a restauração da sessão a rota espera em vez de
// expulsar quem tem cookie válido; sem sessão, redireciona para /acesso.

export const authGuard: CanActivateFn = async () => {
  const session = inject(SessionService);
  const router = inject(Router);

  await session.bootstrap();
  return session.state() === 'authenticated' ? true : router.createUrlTree(['/acesso']);
};
