import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionService } from './session.service';

// Área do administrador (HU-005 AC6): espera o arranque terminar como o authGuard e
// só libera o papel admin. Autenticado de outro papel volta para a própria área;
// anônimo vai ao acesso. O backend segue sendo a autoridade — as rotas da fila
// exigem role=admin e respondem 403 para qualquer outro papel.
export const adminGuard: CanActivateFn = async () => {
  const session = inject(SessionService);
  const router = inject(Router);

  await session.bootstrap();
  if (session.state() !== 'authenticated') {
    return router.createUrlTree(['/acesso']);
  }
  return session.user()?.papel === 'admin'
    ? true
    : router.createUrlTree(['/minha-conta']);
};
