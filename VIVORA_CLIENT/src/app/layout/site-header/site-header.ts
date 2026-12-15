import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';
import { Icone } from '../../shared/icone/icone';

/**
 * Casca pública do VIVORA (ADR-0003 `layout/`): marca + ações de conta que
 * refletem a sessão (HU-002/D11). Anônimo e "carregando" mostram as mesmas
 * entradas seguras (cadastro/acesso — nunca CTA morto); autenticado mostra
 * "Minha conta" e "Sair", que revoga no servidor (SEG-A09) e volta ao início.
 * O cabeçalho ancora a renovação silenciosa do arranque (bootstrap é único
 * por aba — idempotente para guard/páginas que também o âncoram).
 */
@Component({
  selector: 'app-site-header',
  templateUrl: './site-header.html',
  styleUrl: './site-header.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, Icone],
})
export class SiteHeader {
  /** Âncoras de seção da landing — só fazem sentido na própria landing. */
  readonly secoes = input(false);
  protected readonly sessao = inject(SessionService);
  private readonly router = inject(Router);

  constructor() {
    void this.sessao.bootstrap();
  }

  protected sair(): void {
    void this.sessao.logout().then(() => this.router.navigate(['/']));
  }
}
