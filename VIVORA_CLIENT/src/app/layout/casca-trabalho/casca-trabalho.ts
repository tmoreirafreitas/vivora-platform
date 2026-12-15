import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Icone, NomeIcone } from '../../shared/icone/icone';

interface ItemNav {
  rota: string;
  icone: NomeIcone;
  /** Nome completo — nome acessível e rótulo do trilho. */
  rotulo: string;
  /** Rótulo da aba no celular; sempre contido no nome (WCAG 2.5.3). */
  curto: string;
  exato?: boolean;
}

interface GrupoNav {
  titulo: string;
  itens: readonly ItemNav[];
}

interface Ambiente {
  rotuloNav: string;
  rotuloPapel: string;
  grupos: readonly GrupoNav[];
}

const PROFISSIONAL: Ambiente = {
  rotuloNav: 'Navegação do profissional',
  rotuloPapel: 'Profissional de saúde',
  grupos: [
    {
      titulo: 'Atendimento',
      itens: [
        { rota: '/minha-conta', icone: 'hoje', rotulo: 'Hoje', curto: 'Hoje', exato: true },
        { rota: '/minha-conta/agenda', icone: 'agenda', rotulo: 'Agenda', curto: 'Agenda' },
        {
          rota: '/minha-conta/pacientes',
          icone: 'pacientes',
          rotulo: 'Pacientes',
          curto: 'Pacientes',
        },
      ],
    },
    {
      titulo: 'Consultório',
      itens: [
        {
          rota: '/minha-conta/disponibilidade',
          icone: 'disponibilidade',
          rotulo: 'Disponibilidade',
          curto: 'Horários',
        },
        { rota: '/minha-conta/perfil', icone: 'perfil', rotulo: 'Perfil profissional', curto: 'Perfil' },
        {
          rota: '/minha-conta/notificacoes',
          icone: 'notificacoes',
          rotulo: 'Notificações',
          curto: 'Avisos',
        },
      ],
    },
  ],
};

const ADMINISTRACAO: Ambiente = {
  rotuloNav: 'Navegação da administração',
  rotuloPapel: 'Administração',
  grupos: [
    {
      titulo: 'Operação',
      itens: [
        { rota: '/minha-conta', icone: 'inicio', rotulo: 'Início', curto: 'Início', exato: true },
        {
          rota: '/administracao/validacao-de-profissionais',
          icone: 'validacao',
          rotulo: 'Validação de cadastros',
          curto: 'Validação',
        },
      ],
    },
  ],
};

/**
 * Estação de trabalho (Premissa XI): ambiente do profissional e da
 * administração — trilho lateral em tinta com a navegação agrupada pelo
 * trabalho (atendimento × consultório), barra de contexto com a data de hoje
 * e área de conteúdo larga e densa. No celular o trilho vira barra superior
 * e a mesma navegação desce para abas inferiores (um único `nav`).
 * Papel não reconhecido: casca sem navegação, mas com usuário e saída.
 */
@Component({
  selector: 'app-casca-trabalho',
  templateUrl: './casca-trabalho.html',
  styleUrl: './casca-trabalho.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, Icone],
})
export class CascaTrabalho {
  readonly papel = input.required<string | null>();
  readonly nome = input.required<string>();
  readonly sair = output<void>();

  protected readonly ambiente = computed<Ambiente | null>(() => {
    switch (this.papel()) {
      case 'profissional':
        return PROFISSIONAL;
      case 'admin':
        return ADMINISTRACAO;
      default:
        return null;
    }
  });

  protected readonly totalItens = computed(
    () => this.ambiente()?.grupos.reduce((total, grupo) => total + grupo.itens.length, 0) ?? 0,
  );

  protected readonly inicial = computed(
    () => this.nome().trim().charAt(0).toLocaleUpperCase('pt-BR') || '?',
  );

  /** Data de hoje no relógio de quem trabalha — contexto fixo da barra. */
  protected readonly hoje = maiusculaInicial(
    new Intl.DateTimeFormat('pt-BR', {
      weekday: 'long',
      day: 'numeric',
      month: 'long',
    }).format(new Date()),
  );
}

function maiusculaInicial(texto: string): string {
  return texto.charAt(0).toLocaleUpperCase('pt-BR') + texto.slice(1);
}
