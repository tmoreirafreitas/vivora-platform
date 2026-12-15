import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-004 — fronteira do perfil do profissional. Os tipos espelham MeuPerfilResponse,
// PerfilPublicoResponse e SalvarMeuPerfilRequest da API (Vivora.Api/Profiles); sem `any`
// na borda HTTP, como o resto da aplicação.

export interface EspecialidadeVinculada {
  id: string;
  codigo: string;
  nome: string;
}

export interface LocalAtendimento {
  endereco: string | null;
  cidade: string;
  regiao: string | null;
}

export interface MeuPerfil {
  nome: string;
  statusCredenciamento: string;
  perfilCompleto: boolean;
  publicado: boolean;
  especialidades: EspecialidadeVinculada[];
  local: LocalAtendimento | null;
}

export interface PerfilPublico {
  nome: string;
  especialidades: EspecialidadeVinculada[];
  local: LocalAtendimento;
}

export interface SalvarMeuPerfilPayload {
  especialidades: string[];
  cidade: string;
  regiao: string | null;
  endereco: string | null;
}

@Injectable({ providedIn: 'root' })
export class PerfilApiService {
  private readonly http = inject(HttpClient);

  obterMeuPerfil(): Observable<MeuPerfil> {
    return this.http.get<MeuPerfil>(SessionPaths.meuPerfil);
  }

  salvarMeuPerfil(payload: SalvarMeuPerfilPayload): Observable<MeuPerfil> {
    return this.http.put<MeuPerfil>(SessionPaths.meuPerfil, payload);
  }

  obterPerfilPublico(id: string): Observable<PerfilPublico> {
    return this.http.get<PerfilPublico>(SessionPaths.perfilPublico(id));
  }
}
