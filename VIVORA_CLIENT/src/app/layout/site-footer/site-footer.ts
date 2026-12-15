import { ChangeDetectionStrategy, Component } from '@angular/core';

/**
 * Rodapé institucional (HU-001) — bloco em tinta com a marca grande; sem CTA de cadastro (o único vive no cabeçalho fixo).
 */
@Component({
  selector: 'app-site-footer',
  template: `
    <footer class="rodape">
      <div class="rodape__interno">
        <p class="rodape__marca" aria-label="VIVORA">
          <span aria-hidden="true">vivora</span><span class="rodape__agora" aria-hidden="true"></span>
        </p>
        <p class="rodape__lema">
          Agendamento de consultas médicas — do primeiro contato ao atendimento.
        </p>
        <nav class="rodape__nav" aria-label="Seções no rodapé">
          <a href="#beneficios">Benefícios</a>
          <a href="#funcionalidades">Funcionalidades</a>
          <a href="#como-funciona">Como funciona</a>
        </nav>
        <p class="rodape__apoio">© 2026 VIVORA. Todos os direitos reservados.</p>
      </div>
    </footer>
  `,
  styles: `
    .rodape {
      background: var(--cor-superficie-escura);
      color: var(--cor-texto-sobre-escura);
    }

    .rodape__interno {
      display: grid;
      gap: var(--espaco-4);
      max-width: var(--largura-conteudo);
      margin: 0 auto;
      padding: var(--espaco-7) var(--espaco-4) var(--espaco-6);
    }

    .rodape__marca {
      display: inline-flex;
      align-items: flex-end;
      gap: 3px;
      margin: 0;
      font-family: var(--fonte-familia-titulo);
      font-size: 2.5rem;
      font-weight: 700;
      letter-spacing: -0.05em;
      line-height: 1;
    }

    .rodape__agora {
      width: 10px;
      height: 10px;
      margin-bottom: 7px;
      border-radius: 50%;
      background: var(--cor-agora);
    }

    .rodape__lema {
      max-width: 40ch;
      margin: 0;
      color: var(--cor-texto-suave-sobre-escura);
    }

    .rodape__nav {
      display: flex;
      flex-wrap: wrap;
      gap: var(--espaco-2) var(--espaco-5);

      a {
        color: var(--cor-texto-sobre-escura);
        font-size: 0.9375rem;
        text-decoration: none;
      }

      a:hover {
        text-decoration: underline;
      }
    }

    .rodape__apoio {
      margin: var(--espaco-4) 0 0;
      padding-top: var(--espaco-4);
      border-top: 1px solid var(--cor-borda-sobre-escura);
      color: var(--cor-texto-suave-sobre-escura);
      font-size: var(--fonte-texto-apoio);
    }

    @media (min-width: 48rem) {
      .rodape__interno {
        padding-inline: var(--espaco-5);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SiteFooter {}
