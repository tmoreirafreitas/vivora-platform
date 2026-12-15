# [HU-002-cadastro-e-acesso-do-paciente]

> Backlog: [HU-002-cadastro-e-acesso-do-paciente](../backlog.md)

## História
Como paciente, quero criar minha conta, acessar a plataforma e recuperar meu acesso quando necessário, para usar o VIVORA com meus dados sempre disponíveis.

## Critérios de aceitação
- [x] Dado que sou um paciente novo, quando me cadastro com nome, e-mail e senha, então minha conta é criada e entro na plataforma imediatamente, sem necessidade de confirmação por e-mail.
- [x] Dado que já existe uma conta com meu e-mail, quando tento me cadastrar, então a conta não é criada e sou orientado a usar outro e-mail ou entrar na conta existente.
- [x] Dado que tenho conta, quando entro com e-mail e senha corretos, então acesso minha área na plataforma.
- [x] Dado que tenho conta, quando tento entrar com e-mail ou senha incorretos, então não acesso e recebo uma mensagem de erro clara.
- [x] Dado que esqueci minha senha, quando solicito a recuperação informando meu e-mail, então recebo um link para definir uma nova senha e, após defini-la, recupero o acesso.

## Plano de execução
- Dados: conta de paciente com nome, e-mail e senha; e-mail único por conta.
- Backend: casos de uso de cadastro (com validação de campos e de e-mail duplicado), acesso e recuperação de senha com envio de link de redefinição.
- Frontend: telas de cadastro, entrada, solicitação de recuperação e definição de nova senha, com mensagens de erro para cadastro duplicado e credenciais inválidas.
- Testes: cadastro e acesso no caminho feliz, e-mail duplicado, credenciais inválidas e fluxo completo de recuperação.
- Docs: fluxo de autenticação do paciente e contrato da API.

## Fora de escopo
- Cadastro e acesso do profissional de saúde (HU-003).
- Validação de cadastro por administrador (HU-005).
- Edição dos dados do paciente depois da conta criada.
- Entradas de cadastro/acesso do profissional na landing page (HU-001) — aqui é o fluxo em si.

## Sugestões
- Definir validade e uso único do link de redefinição de senha — afeta a segurança do fluxo de recuperação.
- O envio do e-mail de recuperação usa o mesmo canal que a HU-011 construirá para comunicações de agendamento; confirmar se a HU-002 assume um envio de e-mail básico ou espera esse canal.
- Nenhuma HU define como o administrador do VIVORA obtém sua conta; decidir antes da HU-005.

## Entrega
- Concluída em 2026-12-10 (branch `feat/hu-002-cadastro-e-acesso-do-paciente`): todos os critérios de aceitação verificados — backend 134/134 testes verdes (45 de unidade + 7 de arquitetura + 82 de integração no PostgreSQL real, cobertura 91,4% de linhas) e frontend 55/55 testes verdes com cobertura 93/89/86/91 (portão ≥ 85), lint e build limpos — revisão técnica **aprovada com ressalvas**, nenhuma bloqueante.
- Sessão conforme ADR-0007 e SEG-A02–A17: access JWT curto só em memória no navegador, refresh opaco rotativo em cookie `HttpOnly` (`Path` restrito às rotas de sessão) com renovação silenciosa no arranque, detecção de reuso por família e logout que revoga de verdade. Recuperação por link de uso único com resposta uniforme (sem revelar se o e-mail existe) e portões de taxa por IP e por conta.
- A primeira sugestão foi resolvida na implementação: **validade do link de 30 min** (parâmetro `Auth:Jwt:PasswordResetMinutes`), **uso único**, token gravado **só como hash**, nova solicitação revoga o token anterior e a redefinição revoga as sessões da conta (SEG-A10/A13).
- A segunda sugestão foi resolvida a favor do canal definitivo: o e-mail de recuperação usa a central `notifications` + worker SMTP do ADR-0009 (o mesmo da HU-011), com outbox transacional e backoff — não um envio próprio descartável. A terceira (conta do administrador) segue pendente de produto, tratada na HU-005/SEG-A15.
- Documentação viva no mesmo fluxo: os quatro fluxos da HU em [docs/fluxos/cadastro-de-paciente.md](../../fluxos/cadastro-de-paciente.md), [docs/fluxos/acesso-do-paciente.md](../../fluxos/acesso-do-paciente.md), [docs/fluxos/renovacao-e-logout-de-sessao.md](../../fluxos/renovacao-e-logout-de-sessao.md) e [docs/fluxos/recuperacao-de-acesso.md](../../fluxos/recuperacao-de-acesso.md) (cada um com o contrato dos seus endpoints); delta do schema (evento `password_recovery`, coluna `notifications.payload`, validade do link) em [docs/banco/der.md](../../banco/der.md); parâmetros e transporte de token registrados em [docs/arquitetura/estrategia-de-seguranca.md](../../arquitetura/estrategia-de-seguranca.md).
- Pendência assumida na revisão: o contador de falhas de login por conta vive em memória do processo — suficiente para o ambiente local/instância única do ADR-0012; antes de escalar horizontalmente é preciso um tracker compartilhado (rede ou banco).
