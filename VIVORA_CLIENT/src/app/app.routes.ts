import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { adminGuard } from './core/auth/admin.guard';

// Refatoração UX/UI (Premissa XI): os ambientes são rotas-pai com casca
// própria (AppShell) — público na landing/vitrine, paciente e profissional
// em áreas autenticadas distintas. Os caminhos são os mesmos de antes
// (`/minha-conta/*`, `/administracao/*`, `/busca`, `/profissionais/:id`);
// só a casca em volta mudou de estrutural. A vitrine (busca/perfil) é
// anônima por decisão registrada (HU-004/HU-006) e a casca exibe a pública
// para visitantes e a do papel para quem já entrou.
const casca = () =>
  import('./layout/app-shell/app-shell').then((m) => m.AppShell);

export const routes: Routes = [
  {
    path: '',
    loadChildren: () =>
      import('./features/landing/landing.routes').then((m) => m.landingRoutes),
  },
  {
    path: 'cadastro',
    loadChildren: () =>
      import('./features/auth/cadastro.routes').then(
        (m) => m.cadastroRoutes,
      ),
  },
  {
    path: 'acesso',
    loadComponent: () =>
      import('./features/auth/sign-in/sign-in').then((m) => m.SignIn),
  },
  {
    path: 'recuperar-acesso',
    loadComponent: () =>
      import('./features/auth/recuperar-acesso/recuperar-acesso').then(
        (m) => m.RecuperarAcesso,
      ),
  },
  // O token do link de recuperação mora no PATH — proibido em query-string
  // (tokens não vão para URL navegável/history).
  {
    path: 'redefinir-acesso/:token',
    loadComponent: () =>
      import('./features/auth/redefinir-acesso/redefinir-acesso').then(
        (m) => m.RedefinirAcesso,
      ),
  },
  // Área autenticada (paciente/profissional/admin): a casca própria por papel
  // entra aqui, na rota-pai — as telas filhas não carregam cabeçalho algum.
  {
    path: 'minha-conta',
    canActivate: [authGuard],
    loadComponent: casca,
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/conta/minha-conta/minha-conta').then(
            (m) => m.MinhaConta,
          ),
      },
      {
        path: 'cadastro',
        loadComponent: () =>
          import('./features/conta/meu-cadastro/meu-cadastro').then(
            (m) => m.MeuCadastro,
          ),
      },
      {
        path: 'perfil',
        loadComponent: () =>
          import('./features/perfil/editar-meu-perfil/editar-meu-perfil').then(
            (m) => m.EditarMeuPerfil,
          ),
      },
      {
        path: 'disponibilidade',
        loadComponent: () =>
          import(
            './features/disponibilidade/minha-disponibilidade/minha-disponibilidade'
          ).then((m) => m.MinhaDisponibilidade),
      },
      {
        path: 'consultas',
        loadComponent: () =>
          import(
            './features/agendamento/minhas-consultas/minhas-consultas'
          ).then((m) => m.MinhasConsultas),
      },
      {
        path: 'historico',
        loadComponent: () =>
          import('./features/agendamento/meu-historico/meu-historico').then(
            (m) => m.MeuHistorico,
          ),
      },
      {
        path: 'prontuario',
        pathMatch: 'full',
        loadComponent: () =>
          import('./features/clinica/meu-prontuario/meu-prontuario').then(
            (m) => m.MeuProntuario,
          ),
      },
      {
        path: 'agenda',
        loadComponent: () =>
          import(
            './features/agendamento/minha-agenda/minha-agenda'
          ).then((m) => m.MinhaAgenda),
      },
      {
        path: 'agenda/:consultaId/registro',
        loadComponent: () =>
          import(
            './features/clinica/registro-atendimento/registro-atendimento'
          ).then((m) => m.RegistroAtendimento),
      },
      {
        path: 'pacientes',
        loadComponent: () =>
          import('./features/clinica/meus-pacientes/meus-pacientes').then(
            (m) => m.MeusPacientes,
          ),
      },
      {
        path: 'prontuario/:pacienteId',
        loadComponent: () =>
          import('./features/clinica/prontuario/prontuario').then(
            (m) => m.Prontuario,
          ),
      },
      {
        path: 'prontuario/:pacienteId/pedidos-exames/novo',
        loadComponent: () =>
          import('./features/clinica/pedido-exames/pedido-exames').then(
            (m) => m.PedidoDeExames,
          ),
      },
      {
        path: 'prontuario/:pacienteId/pedidos-exames/:pedidoId',
        loadComponent: () =>
          import('./features/clinica/pedido-exames/pedido-exames').then(
            (m) => m.PedidoDeExames,
          ),
      },
      {
        path: 'notificacoes',
        loadComponent: () =>
          import(
            './features/notificacoes/central-notificacoes/central-notificacoes'
          ).then((m) => m.CentralNotificacoes),
      },
    ],
  },
  // HU-005: fila de validação do administrador — só o papel admin entra (o
  // guard espelha a política da rota; o backend segue autoridade e responde 403).
  {
    path: 'administracao',
    canActivate: [adminGuard],
    loadComponent: casca,
    children: [
      {
        path: 'validacao-de-profissionais',
        loadComponent: () =>
          import(
            './features/administracao/validacao-profissionais/validacao-profissionais'
          ).then((m) => m.ValidacaoProfissionais),
      },
    ],
  },
  // Vitrine pública sob a mesma casca estrutural: anônimo vê a pública;
  // autenticado, a navegação do próprio papel (sem itens institucionais).
  {
    path: 'busca',
    loadComponent: casca,
    children: [
      {
        path: '',
        loadComponent: () =>
          import(
            './features/busca/buscar-profissionais/buscar-profissionais'
          ).then((m) => m.BuscarProfissionais),
      },
    ],
  },
  {
    path: 'profissionais',
    loadComponent: casca,
    children: [
      {
        path: ':id',
        loadComponent: () =>
          import('./features/perfil/perfil-publico/perfil-publico').then(
            (m) => m.PerfilPublico,
          ),
      },
    ],
  },
];
