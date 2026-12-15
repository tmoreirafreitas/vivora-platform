/**
 * Rótulo de data/hora compartilhado do cliente: dia abreviado + faixa de
 * relógio de um instante absoluto, no fuso de quem lê (Intl pt-BR). Era
 * copiado em cada tela que formata consultas — uma cópia só, em `shared/`
 * (nunca importa de `features/`).
 */
export function rotuloFaixa(inicioIso: string, fimIso: string): string {
  const inicio = new Date(inicioIso);
  const dia = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'short',
    day: '2-digit',
    month: 'short',
  }).format(inicio);
  const horaInicio = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(inicio);
  const horaFim = new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(fimIso));
  return `${dia} · ${horaInicio}–${horaFim}`;
}

/** Relógio de um instante no fuso de quem lê — "14:30". */
export function horaRelogio(instanteIso: string): string {
  return new Intl.DateTimeFormat('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  }).format(new Date(instanteIso));
}

/** Dia por extenso com a inicial maiúscula — "Quinta-feira, 18 de dezembro". */
export function rotuloDiaLongo(instante: string | Date): string {
  const texto = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
  }).format(typeof instante === 'string' ? new Date(instante) : instante);
  return maiuscula(texto);
}

/** Mês e ano por extenso com a inicial maiúscula — "Dezembro de 2026". */
export function rotuloMesAno(instante: string | Date): string {
  return maiuscula(
    new Intl.DateTimeFormat('pt-BR', { month: 'long', year: 'numeric' }).format(
      typeof instante === 'string' ? new Date(instante) : instante,
    ),
  );
}

function maiuscula(texto: string): string {
  return texto.charAt(0).toLocaleUpperCase('pt-BR') + texto.slice(1);
}

/** Os dois instantes caem no mesmo dia do calendário de quem lê. */
export function mesmoDia(a: Date, b: Date): boolean {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}
