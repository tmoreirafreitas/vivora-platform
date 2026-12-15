# shared — peças reutilizáveis

Wrappers finos, componentes de apresentação e utilitários sem regra de
negócio. A aparência vem dos tokens (`src/styles/`). Regra: `shared/` nunca
importa de `features/`.

- `regua-do-dia/`: a régua do dia, assinatura da identidade "Hora marcada".
  Mostra atendimentos na posição real do dia e a agulha do "agora".
- `icone/`: ícones SVG de linha, sempre `aria-hidden`.
- `data-hora/`: formatadores no fuso de quem lê.
- `mapa-localizacao/`: mapa do local de atendimento.
