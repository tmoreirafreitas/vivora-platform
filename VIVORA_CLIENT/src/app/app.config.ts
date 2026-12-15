import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { traceparentInterceptor } from './core/interceptors/traceparent.interceptor';
import { authInterceptor } from './core/auth/auth.interceptor';
import { routes } from './app.routes';
import { provideOptimus } from '@openng/optimus-ui/config';
import Aura from '@openng/optimus-ui-themes/aura';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Optimus UI (ADR-0003): preset Aura sobre os tokens do VIVORA —
    // `styles/theme/_optimus.scss` remapeia os --p-* para a marca.
    provideOptimus({ theme: { preset: Aura } }),
    provideRouter(routes),
    // HU-002 (ADR-0007/D11): o access token vive só em Signals; o interceptor
    // é o único ponto que o anexa (Bearer) às requisições da API.
    provideHttpClient(
      withInterceptors([traceparentInterceptor, authInterceptor]),
    ),
  ],
};
