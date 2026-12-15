import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { SessionService } from '../../../core/auth/session.service';

/**
 * Meu cadastro do paciente (refatoração UX/UI §5.2): área cadastral separada
 * das informações clínicas, com os dados reais da conta vindos da sessão
 * (nome, e-mail, papel). O backend hoje não guarda CPF, nascimento, telefone
 * nem endereço do paciente (a âncora Patient só tipa o vínculo) e não há
 * endpoint de atualização — esta tela é leitura honesta, sem dado inventado
 * e sem botão decorativo; a edição é evolução de backend registrada na
 * entrega.
 */
@Component({
  selector: 'app-meu-cadastro',
  templateUrl: './meu-cadastro.html',
  styleUrl: './meu-cadastro.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeuCadastro {
  protected readonly sessao = inject(SessionService);

  protected readonly rotuloPapel = computed(() => {
    switch (this.sessao.user()?.papel) {
      case 'paciente':
        return 'Paciente';
      case 'profissional':
        return 'Profissional de saúde';
      case 'admin':
        return 'Administração';
      default:
        return this.sessao.user()?.papel ?? '';
    }
  });

  constructor() {
    void this.sessao.bootstrap();
  }
}
