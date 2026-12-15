import { InjectionToken } from '@angular/core';
import { environment } from '../../../environments/environment';

// Registro de config no `core/` (ADR-0003): services de feature injetam
// API_URL em vez de ler environment diretamente.
export const API_URL = new InjectionToken<string>('API_URL', {
  providedIn: 'root',
  factory: () => environment.apiUrl,
});
