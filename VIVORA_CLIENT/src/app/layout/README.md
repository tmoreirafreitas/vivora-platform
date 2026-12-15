# layout — cascas da aplicação

Um ambiente de navegação por público (Premissa XI; detalhes em
`docs/arquitetura/identidade-visual.md` §4.1):

- `app-shell/`: despacha pela sessão. Paciente vai para `casca-paciente`,
  profissional e administração para `casca-trabalho`, anônimo para a vitrine
  (`site-header` + rota).
- `casca-paciente/`: barra superior clara com navegação em pílulas; no
  celular, abas inferiores.
- `casca-trabalho/`: estação de trabalho com trilho lateral em tinta e barra
  de contexto com a data de hoje; no celular, abas inferiores.
- `site-header/` e `site-footer/`: vitrine pública. As âncoras de seção só
  aparecem na landing (`[secoes]="true"`).
- `auth-portal/`: portal de acesso (entrar, cadastro, recuperar).

Nenhuma casca autenticada mostra navegação institucional, e a UI não cria
item de menu sem contrato no backend.
