import { HttpErrorResponse } from '@angular/common/http';
import { Problema } from './models';

// A borda da API devolve ProblemDetails RFC 9457 (ADR-0008): todo erro chega
// como ESTADO tipado da tela — o componente decide o que mostrar pelo `type`/
// `status`, nunca por try/catch de regra de negócio. Este extrator é a única
// tradução da falha de transporte para o modelo do problema; resposta que não
// é ProblemDetails (rede fora do ar, proxy) devolve null e a tela trata como
// indisponibilidade.

export function extractProblem(erro: unknown): Problema | null {
  if (erro instanceof HttpErrorResponse && isProblema(erro.error)) {
    return erro.error;
  }
  return null;
}

export function isUnavailable(erro: unknown): boolean {
  return erro instanceof HttpErrorResponse && !isProblema(erro.error);
}

function isProblema(valor: unknown): valor is Problema {
  return (
    typeof valor === 'object' &&
    valor !== null &&
    typeof (valor as Problema).status === 'number' &&
    typeof (valor as Problema).detail === 'string'
  );
}
