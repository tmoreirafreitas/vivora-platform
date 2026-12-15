# [HU-003-cadastro-e-acesso-do-profissional]

> Backlog: [HU-003-cadastro-e-acesso-do-profissional](../backlog.md)

## História
Como profissional de saúde, quero criar minha conta com meus dados pessoais e profissionais, para começar a oferecer meus atendimentos no VIVORA.

## Critérios de aceitação
- [x] Dado que sou um profissional novo, quando me cadastro com meus dados pessoais, meu registro no conselho e as especialidades que atendo, então minha conta é criada com status "pendente de validação" e entro na plataforma imediatamente.
- [x] Dado que meu cadastro está incompleto — falta registro no conselho ou especialidade —, quando tento concluir o cadastro, então ele não é concluído e recebo a orientação do que falta.
- [x] Dado que já existe uma conta com meu e-mail, quando tento me cadastrar, então a conta não é criada e sou orientado a usar outro e-mail ou entrar na conta existente.
- [x] Dado que meu cadastro está pendente de validação, quando acesso a plataforma, então posso organizar minha área e meus dados, mas meu perfil não aparece na busca dos pacientes.
- [x] Dado que esqueci minha senha, quando solicito a recuperação informando meu e-mail, então recebo um link para definir uma nova senha e recupero o acesso.

## Plano de execução
- Dados: conta de profissional com dados pessoais, registro no conselho e especialidades (do catálogo fixo do produto); status de cadastro (pendente, aprovado, rejeitado).
- Backend: caso de uso de cadastro de profissional com validação de campos e de e-mail duplicado; regra de não publicação na busca enquanto pendente; acesso e recuperação de senha.
- Frontend: formulário de cadastro com a parte pessoal e a parte profissional, telas de entrada e recuperação, e indicação visível do status "pendente de validação" para o profissional.
- Testes: cadastro completo e incompleto, e-mail duplicado, acesso imediato com status pendente, recuperação de senha.
- Docs: fluxo de cadastro do profissional e contrato da API.

## Fora de escopo
- Validação do cadastro pelo administrador, aprovação e rejeição com motivo (HU-005).
- Configuração detalhada do perfil público e do local de atendimento (HU-004).
- Publicação da grade de disponibilidade (HU-007).
- Envio de documentos comprobatórios — a validação considerará os dados declarados no cadastro.

## Sugestões
- Avaliar se o registro no conselho deve ter validação de formato (mínimo: não vazio) e se um mesmo registro pode aparecer em mais de uma conta.
- A regra "pendente usa tudo, exceto aparecer na busca" atravessa HU-004, HU-005 e HU-006; a publicação fica sob responsabilidade da HU-005.

## Entrega
- Concluída em 2026-12-10 (branch `feat/hu-003-cadastro-e-acesso-do-profissional`): todos os critérios de aceitação verificados — backend 192/192 testes verdes (62 de unidade + 11 de arquitetura + 119 de integração no PostgreSQL real, cobertura de linhas 93,4%) e frontend 66/66 testes verdes com cobertura 92,4/88,6/85,9/90,5 (portão ≥ 85), lint e build limpos — revisão de código **aprovada**, sem bloqueantes.
- Cadastro do profissional com sessão imediata e credenciamento `pendente`: conta (Identity) e credenciamento/especialidades (Profiles) gravados numa transação só; especialidades escolhidas no catálogo fixo do produto, semeado com 12 especialidades iniciais aprovadas — ampliações futuras por migration nova. Acesso, renovação de sessão e recuperação de senha reusam os fluxos da HU-002, com o papel profissional resolvido pela tabela-âncora.
- A primeira sugestão foi resolvida na implementação: **conselho sem validação de formato** (só não vazio) e **sem unicidade** do par (conselho, registro) — decisão registrada em 2026-12-10; a pendência do DER (P2) segue aberta para decisão futura de produto.
- Documentação viva no mesmo fluxo: o fluxo em [docs/fluxos/cadastro-de-profissional.md](../../fluxos/cadastro-de-profissional.md) (contratos de `POST /api/profissionais`, `GET /api/catalogo/especialidades` e `GET /api/profissionais/credenciamento-atual`); delta do schema materializado (âncora, catálogo semeado, credenciamento, vínculos e histórico de envios) registrado no cabeçalho de [docs/banco/der.md](../../banco/der.md).
- Pendência assumida na revisão: as entidades deste fluxo seguiram o padrão vigente de entidades simples com as invariantes nos casos de uso e nos CHECKs do banco, em vez de agregados ricos com comportamento próprio — descompasso com a Premissa III da constituição registrado em 2026-12-10 para uma demanda própria de refatoração de domínio, independente desta história.
