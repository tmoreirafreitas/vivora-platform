import { AbstractControl } from '@angular/forms';

// Padrão único de erro de campo das telas de autenticação (direção "Portal
// sereno"): a mensagem mora ABAIXO do campo, vinculada por aria-describedby;
// erros do servidor (ProblemDetails.errors[].field) têm precedência sobre as
// mensagens locais dos validators — a régua de verdade é o backend.

export type MensagensErro = Partial<
  Record<string, (erro: unknown) => string>
>;

export function mensagemLocal(
  controle: AbstractControl,
  mensagens: MensagensErro,
): string | null {
  for (const chave of Object.keys(controle.errors ?? {})) {
    const mensagem = mensagens[chave];
    if (mensagem) {
      return mensagem(controle.errors?.[chave]);
    }
  }
  return null;
}

export function campoTemErro(
  controle: AbstractControl,
  tentativaDeEnvio: boolean,
  erroRemoto: string | undefined,
): boolean {
  return (
    !!erroRemoto ||
    (controle.invalid && (controle.touched || tentativaDeEnvio))
  );
}

// 'Email' (PropertyName do FluentValidation) → 'email' (nome do controle).
export function controlarParaCampo(
  controles: Record<string, AbstractControl>,
  field: string | null | undefined,
): string | null {
  if (!field) {
    return null;
  }
  const alvo = field.toLowerCase();
  return (
    Object.keys(controles).find((nome) => nome.toLowerCase() === alvo) ?? null
  );
}
