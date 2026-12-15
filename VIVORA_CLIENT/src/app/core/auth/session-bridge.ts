// Ponte de sessão entre abas do mesmo navegador (D11): renovações precisam ser
// coordenadas porque o refresh rotativo é shared (cookie) — duas abas renovando
// ao mesmo tempo reapresentariam o token já rotado e o backend revogaria a
// família inteira (SEG-A07). Web Locks serializa a renovação entre abas;
// BroadcastChannel difunde a sessão nova/encerrada. Em ambientes sem os
// recursos (jsdom) a ponte degrada para no-op — o single-flight por aba do
// SessionService continua valendo.

export const SESSION_LOCK_NAME = 'vivora-session-renew';
export const SESSION_CHANNEL_NAME = 'vivora-session';

export type SessionMessage =
  | { kind: 'session'; session: unknown }
  | { kind: 'cleared' };

export interface SessionBridge {
  post(mensagem: SessionMessage): void;
  subscribe(ouvinte: (mensagem: SessionMessage) => void): void;
  withLock<T>(fn: () => Promise<T>): Promise<T>;
}

export function createSessionBridge(): SessionBridge {
  const canal =
    typeof BroadcastChannel === 'function'
      ? new BroadcastChannel(SESSION_CHANNEL_NAME)
      : null;

  return {
    post(mensagem) {
      canal?.postMessage(mensagem);
    },
    subscribe(ouvinte) {
      canal?.addEventListener('message', (evento: MessageEvent) => {
        ouvinte(evento.data as SessionMessage);
      });
    },
    withLock(fn) {
      const locks = typeof navigator === 'undefined' ? undefined : navigator.locks;
      return locks ? locks.request(SESSION_LOCK_NAME, fn) : fn();
    },
  };
}
