import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-008/HU-009/HU-010 — fronteira do agendamento (módulo Scheduling). Os tipos espelham
// ConsultaConfirmadaResponse, MinhaConsultaResponse, ConsultaDaAgendaResponse,
// ConsultaEncerradaResponse e as páginas da API (Vivora.Api/Scheduling); sem `any`
// na borda HTTP, como o resto da aplicação. Os horários livres nascem em
// Availability (HU-007) mas são consumidos aqui: a escolha do paciente mora na
// página pública do profissional.

export interface HorarioLivre {
  inicio: string;
  fim: string;
}

export interface PaginaHorariosLivres {
  itens: HorarioLivre[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

export interface ConsultaConfirmada {
  id: string;
  profissionalId: string;
  inicio: string;
  fim: string;
  status: string;
}

/** Situações da consulta como a API as devolve (`status`) e aceita no filtro do histórico. */
export type SituacaoConsulta = 'scheduled' | 'completed' | 'cancelled';

export interface MinhaConsulta {
  id: string;
  profissionalId: string;
  profissionalNome: string;
  inicio: string;
  fim: string;
  status: string;
}

export interface ConsultaDaAgenda {
  id: string;
  pacienteId: string;
  pacienteNome: string;
  inicio: string;
  fim: string;
  status: string;
}

export interface PaginaMinhaAgenda {
  itens: ConsultaDaAgenda[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

export interface ConsultaEncerrada {
  id: string;
  pacienteId: string;
  inicio: string;
  fim: string;
  status: string;
}

export interface PaginaMinhasConsultas {
  itens: MinhaConsulta[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

@Injectable({ providedIn: 'root' })
export class AgendamentoApiService {
  private readonly http = inject(HttpClient);

  listarHorariosLivres(
    profissionalId: string,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaHorariosLivres> {
    return this.http.get<PaginaHorariosLivres>(
      `${SessionPaths.horariosLivres(profissionalId)}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  agendarConsulta(profissionalId: string, inicio: string): Observable<ConsultaConfirmada> {
    return this.http.post<ConsultaConfirmada>(SessionPaths.agendarConsulta(profissionalId), {
      inicio,
    });
  }

  listarMinhasConsultas(pagina = 1, tamanhoPagina = 10): Observable<PaginaMinhasConsultas> {
    return this.http.get<PaginaMinhasConsultas>(
      `${SessionPaths.minhasConsultas}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  /** HU-015 — histórico completo do paciente, do mais recente ao mais antigo; situação filtra no servidor. */
  listarMeuHistorico(
    situacao: SituacaoConsulta | null,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaMinhasConsultas> {
    const filtro = situacao ? `&situacao=${situacao}` : '';
    return this.http.get<PaginaMinhasConsultas>(
      `${SessionPaths.meuHistorico}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}${filtro}`,
    );
  }

  listarMinhaAgenda(pagina = 1, tamanhoPagina = 10): Observable<PaginaMinhaAgenda> {
    return this.http.get<PaginaMinhaAgenda>(
      `${SessionPaths.minhaAgenda}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  cancelarConsulta(consultaId: string): Observable<ConsultaEncerrada> {
    return this.http.post<ConsultaEncerrada>(SessionPaths.cancelarConsulta(consultaId), {});
  }

  marcarRealizada(consultaId: string): Observable<ConsultaEncerrada> {
    return this.http.post<ConsultaEncerrada>(SessionPaths.marcarRealizada(consultaId), {});
  }

  cancelarMinhaConsulta(consultaId: string): Observable<ConsultaEncerrada> {
    return this.http.post<ConsultaEncerrada>(
      SessionPaths.cancelarMinhaConsulta(consultaId),
      {},
    );
  }

  remarcarMinhaConsulta(consultaId: string, inicio: string): Observable<ConsultaConfirmada> {
    return this.http.post<ConsultaConfirmada>(
      SessionPaths.remarcarMinhaConsulta(consultaId),
      { inicio },
    );
  }
}
