import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';
import { SiteHeader } from '../site-header/site-header';
import { CascaPaciente } from '../casca-paciente/casca-paciente';
import { CascaTrabalho } from '../casca-trabalho/casca-trabalho';

/**
 * Despachante de ambientes (Premissa XI): a rota-pai decide o layout pelo
 * papel da sessão — o paciente entra num ambiente leve, de barra superior e
 * coluna arejada (`CascaPaciente`); profissional e administração entram na
 * estação de trabalho com trilho lateral (`CascaTrabalho`); o anônimo, na
 * vitrine (busca/perfil), vê a casca pública. Nenhum item institucional
 * atravessa para as áreas autenticadas e nenhum menu aponta para destino sem
 * contrato real. A sessão é ancorada aqui (renovação silenciosa single-flight).
 */
@Component({
  selector: 'app-app-shell',
  templateUrl: './app-shell.html',
  styles: `
    .vitrine {
      max-width: var(--largura-conteudo);
      margin: 0 auto;
      padding: var(--espaco-6) var(--espaco-4) var(--espaco-8);
    }

    @media (min-width: 48rem) {
      .vitrine {
        padding: var(--espaco-7) var(--espaco-5) var(--espaco-8);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, SiteHeader, CascaPaciente, CascaTrabalho],
})
export class AppShell {
  protected readonly sessao = inject(SessionService);
  private readonly router = inject(Router);

  protected readonly autenticado = computed(
    () => this.sessao.state() === 'authenticated',
  );
  protected readonly papel = computed(() => this.sessao.user()?.papel ?? null);
  protected readonly nome = computed(() => this.sessao.user()?.nome ?? '');

  constructor() {
    void this.sessao.bootstrap();
  }

  protected sair(): void {
    void this.sessao.logout().then(() => this.router.navigate(['/']));
  }
}
