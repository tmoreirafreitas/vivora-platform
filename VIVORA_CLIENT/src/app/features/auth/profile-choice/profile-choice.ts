import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * HU-001 CA2 — escolha de perfil antes do cadastro. Os fluxos de cadastro em
 * si são HU-002 (paciente) e HU-003 (profissional).
 */
@Component({
  selector: 'app-profile-choice',
  templateUrl: './profile-choice.html',
  styleUrl: './profile-choice.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
})
export class ProfileChoice {}
