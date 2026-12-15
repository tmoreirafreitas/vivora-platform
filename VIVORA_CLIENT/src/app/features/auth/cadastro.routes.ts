import { Routes } from '@angular/router';

// HU-002/HU-003: os dois cadastros são formulários reais da feature auth —
// paciente (nome/e-mail/senha) e profissional (pessoal + conselho + especialidades
// do catálogo, conta pendente de validação).
export const cadastroRoutes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./profile-choice/profile-choice').then((m) => m.ProfileChoice),
  },
  {
    path: 'paciente',
    loadComponent: () =>
      import('./cadastro-paciente/cadastro-paciente').then((m) => m.CadastroPaciente),
  },
  {
    path: 'profissional',
    loadComponent: () =>
      import('./cadastro-profissional/cadastro-profissional').then(
        (m) => m.CadastroProfissional,
      ),
  },
];
