import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-006 — fronteira da busca pública de profissionais. Os tipos espelham
// PaginaProfissionaisEncontradosResponse / ProfissionalEncontradoResponse da API
// (Vivora.Api/Profiles); sem `any` na borda HTTP, como o resto da aplicação.

export interface EspecialidadeEncontrada {
  id: string;
  codigo: string;
  nome: string;
}

export interface LocalAtendimentoEncontrado {
  endereco: string | null;
  cidade: string;
  regiao: string | null;
}

export interface ProfissionalEncontrado {
  profissionalId: string;
  nome: string;
  especialidades: EspecialidadeEncontrada[];
  local: LocalAtendimentoEncontrado;
}

export interface PaginaProfissionaisEncontrados {
  itens: ProfissionalEncontrado[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

@Injectable({ providedIn: 'root' })
export class BuscaApiService {
  private readonly http = inject(HttpClient);

  buscar(
    especialidadeId: string,
    localidade: string | null,
    pagina: number,
    tamanhoPagina = 10,
  ): Observable<PaginaProfissionaisEncontrados> {
    let params = new HttpParams()
      .set('especialidadeId', especialidadeId)
      .set('pagina', String(pagina))
      .set('tamanhoPagina', String(tamanhoPagina));
    if (localidade) {
      params = params.set('localidade', localidade);
    }
    return this.http.get<PaginaProfissionaisEncontrados>(
      SessionPaths.buscaProfissionais,
      { params },
    );
  }
}
