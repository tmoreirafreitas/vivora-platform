import {
  SESSION_LOCK_NAME,
  createSessionBridge,
} from './session-bridge';

// A ponte real degrada com dignidade em ambientes sem os recursos do navegador
// (jsdom nos testes): sem BroadcastChannel a coordenação entre abas é omitida;
// sem Web Locks o single-flight da aba ainda vale (garantido pelo service).

describe('createSessionBridge', () => {
  it('Deve_PublicarSemCanal_Quando_O_AmbienteNaoSuporta_BroadcastChannel', () => {
    const ponte = createSessionBridge();

    expect(() => ponte.post({ kind: 'cleared' })).not.toThrow();
    expect(() => ponte.subscribe(() => undefined)).not.toThrow();
  });

  it('Deve_ExecutarACaoSemLock_Quando_O_AmbienteNaoSuporta_WebLocks', async () => {
    const ponte = createSessionBridge();

    await expect(ponte.withLock(async () => 'feito')).resolves.toBe('feito');
    expect(SESSION_LOCK_NAME).toBeTruthy();
  });
});
