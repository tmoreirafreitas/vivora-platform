import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SessionPaths } from '../../../core/auth/session-paths';

// HU-012/HU-014 — fronteira do registro de atendimento e do pedido de exames (módulo Clinical). Os tipos espelham
// RegistroAtendimentoResponse, PaginaProntuarioResponse e
// PaginaConsultasRealizadasSemRegistroResponse da API (Vivora.Api/Clinical); sem `any`
// na borda HTTP, como o resto da aplicação.

export interface RegistroAtendimento {
  id: string;
  consultaId: string;
  pacienteId: string;
  profissionalId: string;
  conteudo: string;
  criadoEm: string;
  atualizadoEm: string;
}

// HU-014 — o prontuário intercala registros de atendimento e pedidos de exames
// (ItemDoProntuarioResponse): os campos do outro tipo chegam nulos.
export type TipoItemProntuario = 'registro' | 'pedido-exames';

export interface ItemDoProntuario {
  tipo: TipoItemProntuario;
  id: string;
  autorId: string;
  autorNome: string;
  consultaId: string | null;
  consultaInicio: string | null;
  consultaFim: string | null;
  conteudo: string | null;
  exames: string | null;
  instrucoes: string | null;
  criadoEm: string;
  atualizadoEm: string;
}

export interface PaginaProntuario {
  pacienteId: string;
  pacienteNome: string;
  itens: ItemDoProntuario[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

export interface ConsultaRealizadaSemRegistro {
  id: string;
  inicio: string;
  fim: string;
}

export interface PaginaConsultasRealizadasSemRegistro {
  itens: ConsultaRealizadaSemRegistro[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

// HU-013 — espelha PaginaPacientesVinculadosResponse: só pacientes com vínculo.
export interface PacienteVinculado {
  pacienteId: string;
  pacienteNome: string;
  consultaMaisRecenteInicio: string | null;
  totalRegistros: number;
}

export interface PaginaPacientesVinculados {
  itens: PacienteVinculado[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

// HU-014 — espelha PedidoExamesResponse e SalvarPedidoExamesRequest. HU-015: o pedido pode
// nascer vinculado a um atendimento realizado do par (consultaId só na criação).
export interface PedidoExames {
  id: string;
  pacienteId: string;
  autorId: string;
  exames: string;
  instrucoes: string | null;
  criadoEm: string;
  atualizadoEm: string;
  consultaId: string | null;
}

export interface SalvarPedidoExames {
  exames: string;
  instrucoes: string | null;
  consultaId?: string;
}

@Injectable({ providedIn: 'root' })
export class RegistroApiService {
  private readonly http = inject(HttpClient);

  obterRegistro(consultaId: string): Observable<RegistroAtendimento> {
    return this.http.get<RegistroAtendimento>(SessionPaths.registroAtendimento(consultaId));
  }

  criarRegistro(consultaId: string, conteudo: string): Observable<RegistroAtendimento> {
    return this.http.post<RegistroAtendimento>(SessionPaths.registroAtendimento(consultaId), {
      conteudo,
    });
  }

  editarRegistro(consultaId: string, conteudo: string): Observable<RegistroAtendimento> {
    return this.http.put<RegistroAtendimento>(SessionPaths.registroAtendimento(consultaId), {
      conteudo,
    });
  }

  obterPedidoExames(pacienteId: string, pedidoId: string): Observable<PedidoExames> {
    return this.http.get<PedidoExames>(SessionPaths.pedidoExames(pacienteId, pedidoId));
  }

  criarPedidoExames(pacienteId: string, pedido: SalvarPedidoExames): Observable<PedidoExames> {
    return this.http.post<PedidoExames>(SessionPaths.pedidosExames(pacienteId), pedido);
  }

  editarPedidoExames(
    pacienteId: string,
    pedidoId: string,
    pedido: SalvarPedidoExames,
  ): Observable<PedidoExames> {
    return this.http.put<PedidoExames>(SessionPaths.pedidoExames(pacienteId, pedidoId), pedido);
  }

  listarProntuario(
    pacienteId: string,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaProntuario> {
    return this.http.get<PaginaProntuario>(
      `${SessionPaths.prontuario(pacienteId)}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  /**
   * HU-015 — o prontuário do próprio paciente (titular pelo token), do mais recente ao mais
   * antigo; com consulta, só o registro e os pedidos daquele atendimento.
   */
  listarMeuProntuario(
    consultaId: string | null,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaProntuario> {
    const consulta = consultaId ? `consultaId=${consultaId}&` : '';
    return this.http.get<PaginaProntuario>(
      `${SessionPaths.meuProntuario}?${consulta}pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }

  listarMeusPacientes(
    nome: string,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaPacientesVinculados> {
    const filtro = nome ? `&nome=${encodeURIComponent(nome)}` : '';
    return this.http.get<PaginaPacientesVinculados>(
      `${SessionPaths.meusPacientes}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}${filtro}`,
    );
  }

  listarConsultasRealizadasSemRegistro(
    pacienteId: string,
    pagina = 1,
    tamanhoPagina = 10,
  ): Observable<PaginaConsultasRealizadasSemRegistro> {
    return this.http.get<PaginaConsultasRealizadasSemRegistro>(
      `${SessionPaths.consultasRealizadasSemRegistro(pacienteId)}?pagina=${pagina}&tamanhoPagina=${tamanhoPagina}`,
    );
  }
}
