import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SiteFooter } from '../../../layout/site-footer/site-footer';
import { SiteHeader } from '../../../layout/site-header/site-header';
import { Icone, NomeIcone } from '../../../shared/icone/icone';

/**
 * HU-001 — página inicial institucional do VIVORA para o visitante, na
 * identidade "Hora marcada" (hero claro com a régua de horários, um único
 * bloco em tinta e rodapé em tinta). O único CTA de cadastro mora no cabeçalho fixo (SiteHeader).
 * Conteúdo restrito à primeira entrega (CA5): busca, disponibilidade e
 * agendamento confirmado; proibido mencionar pagamento, prontuário ou exames.
 */
@Component({
  selector: 'app-landing',
  templateUrl: './landing.html',
  styleUrl: './landing.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [SiteHeader, SiteFooter, RouterLink, Icone],
})
export class Landing {
  readonly beneficios: readonly { titulo: string; descricao: string; icone: NomeIcone }[] = [
    {
      titulo: 'O profissional certo',
      icone: 'local',
      descricao:
        'Busque por especialidade e cidade ou região para encontrar exatamente quem atende o que você precisa.',
    },
    {
      titulo: 'Horário confirmado na hora',
      icone: 'relogio',
      descricao:
        'O horário escolhido é garantido no momento do agendamento — sem esperar aprovação do profissional.',
    },
    {
      titulo: 'Sem conflito de horário',
      icone: 'agenda',
      descricao:
        'O VIVORA não permite dois atendimentos no mesmo horário: sua consulta está sempre garantida.',
    },
  ];

  readonly funcionalidades = [
    'Cadastro de paciente e de profissional de saúde',
    'Perfis profissionais verificados pelo VIVORA',
    'Busca por especialidade e cidade ou região',
    'Agenda semanal do profissional com horários livres',
    'Confirmação do agendamento no mesmo momento',
  ];

  // CA4: o passo a passo literal do critério de aceitação — fluxo do paciente.
  readonly passosComoFunciona = [
    'Busque o profissional pela especialidade e cidade ou região.',
    'Escolha um horário livre na agenda dele.',
    'O horário é confirmado na hora do agendamento.',
  ];
}
