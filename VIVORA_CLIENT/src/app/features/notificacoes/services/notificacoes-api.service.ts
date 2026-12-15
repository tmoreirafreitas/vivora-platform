import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-011 — fronteira da central de notificações (módulo Notifications). Os tipos espelham
// NotificacaoResponse, PaginaNotificacoesResponse e MarcarTodasLidasResponse da API
// (Vivora.Api/Notifications); sem `any` na borda HTTP, como o resto da aplicação.

export interface Notificacao {
  id: string;
  evento: string;
  titulo: string;
  corpo: string | null;
  lida: boolean;
  quando: string;
  consultaId: string | null;
}

export interface PaginaNotificacoes {
  itens: Notificacao[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

export interface MarcarTodasResposta {
  marcadas: number;
}

@Injectable({ providedIn: 'root' })
export class NotificacoesApiService {
  private readonly http = inject(HttpClient);

  listar(pagina = 1, tamanhoPagina = 10): Observable<PaginaNotificacoes> {
    return this.http.get<PaginaNotificacoes>(
      `${SessionPaths.centralNotificacoes}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  marcarLida(notificacaoId: string): Observable<Notificacao> {
    return this.http.post<Notificacao>(
      SessionPaths.marcarNotificacaoLida(notificacaoId),
      {},
    );
  }

  marcarTodasLidas(): Observable<MarcarTodasResposta> {
    return this.http.post<MarcarTodasResposta>(
      SessionPaths.marcarTodasNotificacoesLidas,
      {},
    );
  }
}
