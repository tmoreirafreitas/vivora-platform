import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { Icone, NomeIcone } from '../../shared/icone/icone';

interface ItemNav {
  rota: string;
  icone: NomeIcone;
  /** Nome completo — é o nome acessível e a dica do ícone. */
  rotulo: string;
  /** Rótulo visível da aba; sempre contido no nome (WCAG 2.5.3). */
  curto: string;
  exato?: boolean;
}

/**
 * Ambiente do paciente (Premissa XI): leve e arejado — barra superior clara
 * com a navegação em pílulas e coluna central estreita; no celular a mesma
 * navegação desce para uma barra de abas inferior (um único `nav`, só o
 * layout muda). Só destinos com contrato real (HU-006/008/010/011/015/002).
 * Com sete destinos, a aba ativa é a única com rótulo até a tela larga — as
 * demais mostram o ícone e levam o nome completo como nome acessível e dica.
 */
@Component({
  selector: 'app-casca-paciente',
  templateUrl: './casca-paciente.html',
  styleUrl: './casca-paciente.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, RouterLinkActive, Icone],
})
export class CascaPaciente {
  readonly nome = input.required<string>();
  readonly sair = output<void>();

  protected readonly inicial = computed(
    () => this.nome().trim().charAt(0).toLocaleUpperCase('pt-BR') || '?',
  );

  protected readonly itens: readonly ItemNav[] = [
    { rota: '/minha-conta', icone: 'inicio', rotulo: 'Início', curto: 'Início', exato: true },
    { rota: '/busca', icone: 'busca', rotulo: 'Buscar profissionais', curto: 'Buscar' },
    { rota: '/minha-conta/consultas', icone: 'consultas', rotulo: 'Minhas consultas', curto: 'Consultas' },
    { rota: '/minha-conta/historico', icone: 'historico', rotulo: 'Histórico de consultas', curto: 'Histórico' },
    { rota: '/minha-conta/prontuario', icone: 'prontuario', rotulo: 'Meu prontuário', curto: 'Prontuário' },
    { rota: '/minha-conta/notificacoes', icone: 'notificacoes', rotulo: 'Notificações', curto: 'Notificações' },
    { rota: '/minha-conta/cadastro', icone: 'cadastro', rotulo: 'Meu cadastro', curto: 'Cadastro' },
  ];
}
