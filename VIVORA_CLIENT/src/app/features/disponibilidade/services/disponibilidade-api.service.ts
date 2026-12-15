import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-007 — fronteira da disponibilidade do profissional. Os tipos espelham
// MinhaDisponibilidadeResponse, ExcecaoResponse e os pedidos da API
// (Vivora.Api/Availability); sem `any` na borda HTTP, como o resto da aplicação.

export interface FaixaGrade {
  id: string;
  diaSemana: number;
  inicio: string;
  fim: string;
}

export interface ExcecaoDisponibilidade {
  id: string;
  tipo: string;
  inicio: string;
  fim: string;
  motivo: string | null;
}

export interface MinhaDisponibilidade {
  duracaoMinutos: number;
  fuso: string;
  faixas: FaixaGrade[];
  excecoes: ExcecaoDisponibilidade[];
}

export interface SalvarGradePayload {
  duracaoMinutos: number;
  faixas: { diaSemana: number; inicio: string; fim: string }[];
}

export interface PaginaExcecoes {
  itens: ExcecaoDisponibilidade[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

export interface CriarBloqueioPayload {
  tipo: string;
  inicioLocal: string;
  fimLocal: string;
  motivo: string | null;
}

@Injectable({ providedIn: 'root' })
export class DisponibilidadeApiService {
  private readonly http = inject(HttpClient);

  obterMinhaDisponibilidade(): Observable<MinhaDisponibilidade> {
    return this.http.get<MinhaDisponibilidade>(SessionPaths.minhaDisponibilidade);
  }

  salvarGrade(payload: SalvarGradePayload): Observable<MinhaDisponibilidade> {
    return this.http.put<MinhaDisponibilidade>(
      SessionPaths.minhaDisponibilidade,
      payload,
    );
  }

  listarBloqueios(pagina = 1, tamanhoPagina = 10): Observable<PaginaExcecoes> {
    return this.http.get<PaginaExcecoes>(
      `${SessionPaths.minhasExcecoes}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  criarBloqueio(payload: CriarBloqueioPayload): Observable<ExcecaoDisponibilidade> {
    return this.http.post<ExcecaoDisponibilidade>(
      SessionPaths.minhasExcecoes,
      payload,
    );
  }

  removerBloqueio(id: string): Observable<void> {
    return this.http.delete<void>(SessionPaths.minhaExcecao(id));
  }
}
