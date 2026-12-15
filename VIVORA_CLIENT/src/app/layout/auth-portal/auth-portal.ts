import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * Casca das telas de autenticação (identidade "Hora marcada"): painel
 * em tinta com a marca, o numeral do horário confirmado e uma frase de
 * domínio; formulário sobre porcelana. Empilha no estreito.
 */
@Component({
  selector: 'app-auth-portal',
  templateUrl: './auth-portal.html',
  styleUrl: './auth-portal.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
})
export class AuthPortal {}
