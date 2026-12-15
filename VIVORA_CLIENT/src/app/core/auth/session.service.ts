import { Injectable, InjectionToken, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { SessaoEmitida, UsuarioResumo } from './models';
import { CSRF_HEADER, CSRF_VALUE, SessionPaths } from './session-paths';
import {
  SessionBridge,
  SessionMessage,
  createSessionBridge,
} from './session-bridge';

// Sessão do VIVORA (HU-002 · D11/SEG-A04–A10):
// - o access JWT vive EXCLUSIVAMENTE em Signals na memória — proibido
//   localStorage/sessionStorage/URL (SEG-A04/A05); caiu o F5, a credencial de
//   longa vida é o cookie HttpOnly, nunca um token nosso;
// - arranque = renovação silenciosa dirigida pelo cookie: a SPA nasce
//   "carregando sessão" e resolve sozinha (F5 não pisca conteúdo errado);
// - UMA renovação em voo por aba (single-flight) + Web Locks/BroadcastChannel
//   entre abas — com refresh rotativo, duas abas renovando juntas reapresentariam
//   o token rotado e derrubariam a família (SEG-A07);
// - toda mutação dirigida pelo cookie (renovação/logout) envia o header
//   anti-CSRF que a borda exige (SEG-A17);
// - logout revoga no servidor (SEG-A09) e descarta o estado local mesmo se a
//   revogação falhar — o acesso local já era.

export type { SessionBridge, SessionMessage } from './session-bridge';

export type SessionState = 'loading' | 'authenticated' | 'anonymous';

export const SESSION_BRIDGE = new InjectionToken<SessionBridge>('SESSION_BRIDGE', {
  providedIn: 'root',
  factory: () => createSessionBridge(),
});

@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly http = inject(HttpClient);
  private readonly bridge = inject(SESSION_BRIDGE);

  private readonly _state = signal<SessionState>('loading');
  private readonly _user = signal<UsuarioResumo | null>(null);
  private readonly _accessToken = signal<string | null>(null);

  readonly state = this._state.asReadonly();
  readonly user = this._user.asReadonly();
  readonly accessToken = this._accessToken.asReadonly();

  private bootstrapPromise: Promise<void> | null = null;

  constructor() {
    this.bridge.subscribe((mensagem) => this.aplicarMensagemRemota(mensagem));
  }

  /** Arranque/âncora do guard: uma única renovação em voo; idempotente. */
  bootstrap(): Promise<void> {
    this.bootstrapPromise ??= this.bridge.withLock(async () => {
      if (this.state() === 'authenticated') return; // outra aba já renovou
      try {
        const sessao = await firstValueFrom(
          this.http.post<SessaoEmitida>(SessionPaths.renew, null, {
            headers: { [CSRF_HEADER]: CSRF_VALUE },
          }),
        );
        this.adoptSession(sessao);
      } catch {
        // Falha na renovação: só derruba quem ainda não tem sessão assumida
        // (um login concluído durante o voo da renovação vence o 401 antigo).
        if (this.state() !== 'authenticated') {
          this.descartar();
        }
      }
    });
    return this.bootstrapPromise;
  }

  /** AC3: entrada na plataforma — sucesso assume a sessão; falha sobe para a tela tratar. */
  async login(email: string, senha: string): Promise<SessaoEmitida> {
    const sessao = await firstValueFrom(
      this.http.post<SessaoEmitida>(SessionPaths.sessions, { email, senha }),
    );
    this.adoptSession(sessao);
    return sessao;
  }

  /** AC1: cadastro chega com sessão imediata no corpo — só assume. */
  adoptSession(sessao: SessaoEmitida): void {
    this._accessToken.set(sessao.accessToken);
    this._user.set(sessao.usuario);
    this._state.set('authenticated');
    this.bridge.post({ kind: 'session', session: sessao });
  }

  /** SEG-A09: revoga no servidor e descarta o estado local sempre. */
  async logout(): Promise<void> {
    try {
      await firstValueFrom(
        this.http.post<void>(SessionPaths.logout, null, {
          headers: { [CSRF_HEADER]: CSRF_VALUE },
        }),
      );
    } catch {
      // Sem revogação no servidor o cookie morto ainda morre no navegador;
      // o estado local é descartado de qualquer forma (fail-safe).
    }
    this.descartar();
    this.bridge.post({ kind: 'cleared' });
  }

  private aplicarMensagemRemota(mensagem: SessionMessage): void {
    if (mensagem.kind === 'cleared') {
      this.descartar();
      return;
    }
    this.aplicarLocal(mensagem.session as SessaoEmitida);
  }

  private aplicarLocal(sessao: SessaoEmitida): void {
    this._accessToken.set(sessao.accessToken);
    this._user.set(sessao.usuario);
    this._state.set('authenticated');
  }

  private descartar(): void {
    this._accessToken.set(null);
    this._user.set(null);
    this._state.set('anonymous');
  }
}
