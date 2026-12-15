// Destino pós-autenticação (HU-008 AC4): quem foi ao login/cadastro a partir de uma
// ação chega de volta à página onde estava. O retorno viaja como query param `returnUrl`
// e é validado aqui, no único lugar: só caminho interno absoluto vale — URL externa,
// protocolo-relativa ou de volta ao próprio login/cadastro nunca é destino (anti
// open-redirect); qualquer dúvida cai na área padrão da conta.

const DESTINO_PADRAO = '/minha-conta';

export function destinoPosLogin(returnUrl: string | null | undefined): string {
  if (
    !returnUrl ||
    !returnUrl.startsWith('/') ||
    returnUrl.startsWith('//') ||
    returnUrl.includes('\\') ||
    returnUrl.includes('://')
  ) {
    return DESTINO_PADRAO;
  }

  const caminho = returnUrl.split('?')[0];
  if (
    caminho === '/acesso' ||
    caminho === '/cadastro' ||
    caminho.startsWith('/cadastro/')
  ) {
    return DESTINO_PADRAO;
  }

  return returnUrl;
}

/** O retorno válido para propagar entre acesso e cadastro — nulo quando é o padrão. */
export function retornoParaPropagar(returnUrl: string | null | undefined): string | null {
  const destino = destinoPosLogin(returnUrl);
  return destino === DESTINO_PADRAO ? null : destino;
}
