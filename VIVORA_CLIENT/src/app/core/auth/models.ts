// Tipos da fronteira de identidade — espelham o contrato publicado pela API
// (Vivora.Api/Identity: SessaoEmitidaResponse / UsuarioResumo; o Problema espelha
// o ProblemDetails do framework com a extensão errors[]).
// Sem `any` na borda HTTP.

export interface UsuarioResumo {
  id: string;
  nome: string;
  email: string;
  papel: string;
}

export interface SessaoEmitida {
  accessToken: string;
  tokenType: string;
  expiresIn: number;
  usuario: UsuarioResumo;
}

// Credenciamento vigente do profissional (HU-003 AC4, HU-005) — espelha
// CredenciamentoAtualResponse (Vivora.Api/Profiles). O status vem do endpoint dedicado
// de Profiles, nunca da sessão: a fronteira de módulo não deixa o Identity conhecê-lo.
// HU-005: quando rejeitado, motivoRejeicao traz o motivo da análise para o profissional
// corrigir os dados; nos demais status é nulo.
export interface CredenciamentoAtual {
  statusCredenciamento: string;
  nomeConselho: string;
  registroConselho: string;
  enviadoEm: string;
  motivoRejeicao: string | null;
}

export interface ProblemaErro {
  code: string;
  message: string;
  field?: string | null;
}

export interface Problema {
  type: string;
  title: string;
  status: number;
  detail: string;
  errors?: ProblemaErro[];
}
