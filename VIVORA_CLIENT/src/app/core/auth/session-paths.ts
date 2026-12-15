// Caminhos da API de identidade — espelham as constantes de IdentityEndpoints.cs
// (VIVORA_SERVICE). Se o contrato mudar, estes nomes mudam junto (mock desatualizado
// é teste verde mentindo).

export const SessionPaths = {
  cadastroPaciente: '/api/identidade/pacientes',
  cadastroProfissional: '/api/profissionais',
  especialidades: '/api/catalogo/especialidades',
  credenciamentoAtual: '/api/profissionais/credenciamento-atual',
  reenviarCredenciamento: '/api/profissionais/meu-credenciamento/reenviar',
  filaValidacao: '/api/administracao/credenciamentos/pendentes',
  aprovarCredenciamento: (id: string) =>
    `/api/administracao/credenciamentos/${id}/aprovar`,
  rejeitarCredenciamento: (id: string) =>
    `/api/administracao/credenciamentos/${id}/rejeitar`,
  meuPerfil: '/api/profissionais/meu-perfil',
  perfilPublico: (id: string) => `/api/profissionais/${id}/perfil-publico`,
  minhaDisponibilidade: '/api/profissionais/minha-disponibilidade',
  minhasExcecoes: '/api/profissionais/minhas-excecoes',
  minhaExcecao: (id: string) => `/api/profissionais/minhas-excecoes/${id}`,
  buscaProfissionais: '/api/profissionais/busca',
  horariosLivres: (id: string) => `/api/profissionais/${id}/horarios-livres`,
  agendarConsulta: (id: string) => `/api/profissionais/${id}/consultas`,
  minhasConsultas: '/api/pacientes/minhas-consultas',
  meuHistorico: '/api/pacientes/meu-historico',
  meuProntuario: '/api/pacientes/meu-prontuario',
  cancelarMinhaConsulta: (id: string) =>
    `/api/pacientes/minhas-consultas/${id}/cancelar`,
  remarcarMinhaConsulta: (id: string) =>
    `/api/pacientes/minhas-consultas/${id}/remarcar`,
  minhaAgenda: '/api/profissionais/minha-agenda',
  cancelarConsulta: (id: string) =>
    `/api/profissionais/minha-agenda/${id}/cancelar`,
  marcarRealizada: (id: string) =>
    `/api/profissionais/minha-agenda/${id}/marcar-realizada`,
  registroAtendimento: (consultaId: string) =>
    `/api/profissionais/minha-agenda/${consultaId}/registro`,
  meusPacientes: '/api/profissionais/meus-pacientes',
  prontuario: (pacienteId: string) => `/api/profissionais/prontuario/${pacienteId}`,
  consultasRealizadasSemRegistro: (pacienteId: string) =>
    `/api/profissionais/prontuario/${pacienteId}/consultas-realizadas`,
  pedidosExames: (pacienteId: string) =>
    `/api/profissionais/prontuario/${pacienteId}/pedidos-exames`,
  pedidoExames: (pacienteId: string, pedidoId: string) =>
    `/api/profissionais/prontuario/${pacienteId}/pedidos-exames/${pedidoId}`,
  centralNotificacoes: '/api/notificacoes',
  marcarNotificacaoLida: (id: string) => `/api/notificacoes/${id}/ler`,
  marcarTodasNotificacoesLidas: '/api/notificacoes/ler-todas',
  sessions: '/api/identidade/sessoes',
  renew: '/api/identidade/sessoes/renovacao',
  logout: '/api/identidade/sessoes/sair',
  current: '/api/identidade/sessoes/atual',
  recovery: '/api/identidade/recuperacao',
  reset: '/api/identidade/recuperacao/redefinicao',
} as const;

// Cabeçalho custom anti-CSRF (D11/SEG-A17): o portão da API exige PRESENÇA e
// valor não-vazio; o valor em si não é segredo (não autenticidade, é
// same-origin — um site externo não consegue anexar header custom).
export const CSRF_HEADER = 'X-Vivora-CSRF';
export const CSRF_VALUE = 'confirmado';
