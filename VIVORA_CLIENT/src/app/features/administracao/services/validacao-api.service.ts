import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';
import { CredenciamentoAtual } from '../../../core/auth/models';

// HU-005 — fronteira da validação de cadastros. Os tipos espelham
// PaginaCredenciamentosPendentesResponse / CredenciamentoPendenteResponse e
// o pedido de rejeição da API (Vivora.Api/Profiles); sem `any` na borda HTTP.

export interface CredenciamentoPendente {
  profissionalId: string;
  nome: string;
  email: string;
  nomeConselho: string;
  registroConselho: string;
  enviadoEm: string;
  totalReenvios: number;
  especialidades: string[];
}

export interface PaginaCredenciamentosPendentes {
  itens: CredenciamentoPendente[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

@Injectable({ providedIn: 'root' })
export class ValidacaoApiService {
  private readonly http = inject(HttpClient);

  listarPendentes(
    pagina: number,
    tamanhoPagina = 10,
  ): Observable<PaginaCredenciamentosPendentes> {
    const params = new HttpParams()
      .set('pagina', String(pagina))
      .set('tamanhoPagina', String(tamanhoPagina));
    return this.http.get<PaginaCredenciamentosPendentes>(
      SessionPaths.filaValidacao,
      { params },
    );
  }

  aprovar(profissionalId: string): Observable<CredenciamentoAtual> {
    return this.http.post<CredenciamentoAtual>(
      SessionPaths.aprovarCredenciamento(profissionalId),
      {},
    );
  }

  rejeitar(
    profissionalId: string,
    motivo: string,
  ): Observable<CredenciamentoAtual> {
    return this.http.post<CredenciamentoAtual>(
      SessionPaths.rejeitarCredenciamento(profissionalId),
      { motivo },
    );
  }
}
