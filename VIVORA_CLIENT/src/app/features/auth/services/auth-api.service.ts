import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { EMPTY, Observable, expand, reduce } from 'rxjs';
import { SessaoEmitida } from '../../../core/auth/models';
import { SessionPaths } from '../../../core/auth/session-paths';

// Casos de uso de identidade que NÃO carregam sessão — cadastro devolve a
// sessão no corpo (AC1: quem cadastra já é autenticado; quem assume a sessão
// é o SessionService). Recuperação/redefinição são dirigidas por credencial,
// sem cookie e sem access (D11/SEG-A17).

export interface CadastroPacientePayload {
  nome: string;
  email: string;
  senha: string;
}

export interface RedefinicaoPayload {
  email: string;
  token: string;
  senha: string;
}

// HU-003 — cadastro de profissional e catálogo que alimenta o seletor. Os tipos
// espelham CadastroProfissionalRequest e PaginaEspecialidadesResponse da API
// (Vivora.Api/Profiles e Vivora.Api/Catalog); sem `any` na borda HTTP.
export interface CadastroProfissionalPayload {
  nome: string;
  email: string;
  senha: string;
  nomeConselho: string;
  registroConselho: string;
  especialidades: string[];
}

export interface EspecialidadeResumo {
  id: string;
  codigo: string;
  nome: string;
}

export interface PaginaEspecialidades {
  itens: EspecialidadeResumo[];
  pagina: number;
  tamanhoPagina: number;
  totalRegistros: number;
  totalPaginas: number;
  temProximaPagina: boolean;
  temPaginaAnterior: boolean;
}

@Injectable({ providedIn: 'root' })
export class AuthApiService {
  private readonly http = inject(HttpClient);

  cadastrarPaciente(payload: CadastroPacientePayload): Observable<SessaoEmitida> {
    return this.http.post<SessaoEmitida>(SessionPaths.cadastroPaciente, payload);
  }

  cadastrarProfissional(payload: CadastroProfissionalPayload): Observable<SessaoEmitida> {
    return this.http.post<SessaoEmitida>(SessionPaths.cadastroProfissional, payload);
  }

  // Catálogo fixo inteiro para a escolha do cadastro: páginas de 100 (máx. da Premissa V)
  // seguidas até esgotar — truncar na primeira página esconderia especialidades quando o
  // rol crescer além de 100, sem nenhum aviso. A paginação de fato é da busca (HU-006).
  listarEspecialidades(): Observable<PaginaEspecialidades> {
    const pagina = (numero: number): Observable<PaginaEspecialidades> =>
      this.http.get<PaginaEspecialidades>(
        `${SessionPaths.especialidades}?pagina=${numero}&tamanhoPagina=100`,
      );
    const inicial: PaginaEspecialidades = {
      itens: [],
      pagina: 1,
      tamanhoPagina: 100,
      totalRegistros: 0,
      totalPaginas: 1,
      temProximaPagina: false,
      temPaginaAnterior: false,
    };
    return pagina(1).pipe(
      expand((atual) =>
        atual.temProximaPagina ? pagina(atual.pagina + 1) : EMPTY,
      ),
      reduce(
        (acumulado, atual) => ({
          ...atual,
          itens: [...acumulado.itens, ...atual.itens],
        }),
        inicial,
      ),
    );
  }

  solicitarRecuperacao(email: string): Observable<void> {
    return this.http.post<void>(SessionPaths.recovery, { email });
  }

  redefinirSenha(payload: RedefinicaoPayload): Observable<void> {
    return this.http.post<void>(SessionPaths.reset, payload);
  }
}
