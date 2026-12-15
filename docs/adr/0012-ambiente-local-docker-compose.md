# ADR-0012: Ambiente local — Docker Compose de infraestrutura apenas (Postgres 17 + Mailpit)

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2/D5; dev-only, app no host). **Parcialmente substituída pelo [ADR-0016](0016-containerizacao-da-aplicacao.md) em 2026-12-14**: o item 1 (nenhum serviço de aplicação no compose) deixa de valer — a aplicação passa a ter imagem por projeto e sobe no mesmo arquivo. Os demais itens continuam vigentes e este documento preserva a decisão original.
**Data:** 08/12/2026
**Relacionados:** ADR-0002 (app roda no host), ADR-0004 (PostgreSQL), ADR-0005 (`btree_gist` por migration), ADR-0006 (parâmetros de configuração), ADR-0007 (admin por seed), ADR-0009 (SMTP), ADR-0011 (mesma imagem no Testcontainers), ADR-0016 (aplicação em container no mesmo compose)

## Contexto

Todo o resto do blueprint depende de um ambiente local mínimo que suba com um comando: o banco precisa ser o **mesmo engine** do teste de integração e da futura produção (ADR-0004) e precisa aceitar a extensão `btree_gist` (ADR-0005); o e-mail precisa de um destinatário que não entregue de verdade (ADR-0009) para HU-002, HU-003, HU-005 e HU-011; o primeiro administrador entra por variável de ambiente (ADR-0007, decisão D7); a janela de horizonte e o fuso padrão são parâmetros (ADR-0006). O desenvolvimento acontece em máquina Windows, a aplicação é .NET no host e o Angular roda no host. Não há requisito de paridade com produção declarada no backlog, e o produto ainda não escolheu provedor de nuvem.

## Problema

Definir o que entra e o que **não** entra no ambiente de desenvolvimento, de modo que: (a) a suíte de integração do ADR-0011 rode contra o mesmo engine e a mesma imagem do ambiente local; (b) a extensão exigida pelo ADR-0005 exista no banco de dev sem criar um segundo caminho de schema paralelo às migrations; (c) nenhum segredo real nem entrega de e-mail verdadeira apareça no caminho de desenvolvimento; (d) o ambiente não esconda o custo de rodar a aplicação em container quando isso ainda não é decisão; e (e) o ambiente local não vire, por inércia, a arquitetura de produção.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Instalar Postgres e um SMTP nativamente no Windows** | Sem Docker | Rejeitada: instalação manual por máquina, versão divergente, sem reproduibilidade entre desenvolvedores, e o Testcontainers do ADR-0011 já obriga Docker no ambiente de desenvolvimento de qualquer forma |
| **Docker Compose completo (app backend + app frontend + infra)** | Paridade com um futuro deploy; "roda tudo com um comando" | Rejeitada para a primeira entrega: *debug* de .NET e recarregamento do Angular dentro de container em Windows têm atrito real de performance e de ferramenta; introduz Dockerfile/Compose de aplicação cuja forma ainda não é decisão (ADR-0002 escolhe `dotnet run` no host). Adotável por novo ADR quando existir requisito de deploy em container |
| **Postgres com volume de init script SQL (`initdb.d/*.sql`)** criando a extensão e tabelas | Extensão garantida na subida | Rejeitada: criaria **duas** fontes de schema (script de init + migrations do app), o que viola a Premissa II e faria o banco de dev divergir do banco de teste do Testcontainers, que só recebe migrations |
| **Servidor SMTP real (Gmail, Mailhog próprio, provedor)** | Configuração "mais realista" | Rejeitada: entrega real a partir de dev é risco de envio acidental; provedor exige credencial verdadeira no `.env`, o que a Premissa VI/segurança desaconselha em ambiente compartilhado |
| **Testcontainers também para o ambiente de dev** | Ambiente sob demanda, zero arquivo de composição | Rejeitada: ambiente de dev precisa ser **persistente** (dados de teste que sobrevivem ao reinício do app e ao fim do dia), e a equipe precisa de ferramenta visual (UI do Mailpit, cliente SQL na porta padrão) |
| **Compose de infraestrutura apenas, app no host** — **adotada** | Paridade parcial com produção; app fora de container | **Adotada** |

## Decisão

O ambiente de desenvolvimento é **infraestrutura apenas**, declarado em `infra/docker-compose.yml` (arquivo já materializado no projeto; este ADR o registra e o vincula às decisões, sem reescrevê-lo):

| Serviço | Imagem | Portas | Papel |
|---|---|---|---|
| `postgres` | **`postgres:17-alpine`** | `5432` | Banco único da aplicação (ADR-0004). DB/usuário `vivora`, senha `vivora` — **descartável, dev-only**, nunca reutilizada fora do dev |
| `mailpit` | `axllent/mailpit` | `1025` (SMTP) · `8025` (UI web) | Captador de e-mail: aceita e guarda, **não entrega**. UI em `http://localhost:8025` para ver confirmações, lembretes e links de recuperação |

Vinculações:

1. **Nenhum serviço de aplicação no compose** — *substituído pelo ADR-0016 (2026-12-14)*: backend e Angular passaram a ter imagem por projeto (`VIVORA_SERVICE/docker/`, `VIVORA_CLIENT/docker/`) e sobem no mesmo arquivo. O princípio que motivou a restrição permanece registrado: este arquivo não é a arquitetura de produção de referência e não cresce sem ADR — foi o ADR-0016 que autorizou o crescimento, mantendo infra e aplicação separadas como serviços, não como um ambiente único indiferenciado. Antes dele, backend e Angular rodavam no host (`dotnet run` / `ng serve` — ADR-0002 e ADR-0003), caminho que continua válido para desenvolvimento e para a suíte de integração.
2. **Schema é feito exclusivamente por migration do aplicativo** (ADR-0004), aplicada pelo próprio app no start de dev. Isso inclui `CREATE EXTENSION btree_gist` (ADR-0005). **Proibido** colocar DDL de schema em init script no compose: a migração é a fonte única, porque o Testcontainers do ADR-0011 só recebe migrations e precisa aplicar exatamente as mesmas constraints.
3. **A imagem do banco de dev é a imagem usada nos testes de integração** (ADR-0011): `postgres:17-alpine`. Mudar a versão do engine exige mudar os dois e reavaliar o ADR-0004.
4. **SMTP de dev aponta para `localhost:1025`** (ADR-0009). Proibido configurar entrega real em ambiente de desenvolvimento.
5. **Configuração por variável de ambiente** com `.env` de exemplo versionado (`*.env.example`) e valores reais fora do versionamento (Premissa VI). Chaves mínimas: conexão do Postgres, host/porta/remetente do SMTP, segredo de assinatura do JWT (ADR-0007), variáveis de seed do primeiro administrador (ADR-0007, D7) e parâmetros de domínio — fuso padrão `America/Sao_Paulo` e horizonte de agenda, hoje em 60 dias (ADR-0006).
6. **Volume nomeado** (`vivora-postgres-data`) para o dado sobreviver ao reinício dos containers; **rede própria** para isolar; `healthcheck` nos dois serviços para que subir o ambiente seja verificável; `restart: unless-stopped` para não depender de lembrar de subir depois do reboot.
7. **Comandos de operação** ficam a cargo da especialista de ambiente (`ape-docker`): subir, parar, reiniciar, limpar volume e diagnosticar porta ocupada. O desenvolvedor não precisa conhecer os comandos.
8. **Produção não é decidida aqui**: o ambiente de produção (provedor, gerenciado ou não, containers de aplicação, relay SMTP com SPF/DKIM/DMARC) continua em aberto, com uma **condição** herdada do ADR-0005 — o provedor do banco precisa permitir `CREATE EXTENSION btree_gist` e restrição de exclusão por `gist`; se não permitir, o ADR-0005 é reaberto.

## Justificativa

O Testcontainers (ADR-0011) já torna o Docker inevitável no ambiente de desenvolvimento, então usá-lo para o Postgres de dev é de graça — e garante a propriedade que a constituição e o ADR-0005 exigem: banco, constraints e extensão idênticos em dev, teste e produção. Manter a aplicação fora de container remove o atrito de *debug* e de recarregamento que não agrega nada a um time pequeno, e evita decidir agora a forma de deploy. Manter o schema só em migration é o que impede a divergência silenciosa entre "o banco do colega" e "o banco do teste". O Mailpit é escolhido porque transforma "o e-mail chegou?" em algo verificável sem credencial de provedor, atendendo HU-002/HU-003 desde a primeira fatia e HU-011 depois, e porque o ADR-0009 define o e-mail como canal de melhor esforço atrás de uma abstração — o adaptador SMTP trocado depois por provedor não altera o ambiente local de fundo.

## Consequências

### Positivas

- Subir o ambiente é um comando; o novo desenvolvedor começa com banco e e-mail funcionando (a skill de ambiente executa e explica).
- `btree_gist` e as restrições do ADR-0005 existem em dev, então a regra de não-conflito é exercitada localmente, não só no CI.
- Testes de integração e ambiente local usam a mesma imagem: o que o teste prova vale para a máquina de quem desenvolve (ADR-0011).
- UI do Mailpit dá visibilidade imediata de links de recuperação e lembretes — indispensável para desenvolver HU-002 e HU-011 sem um provedor.
- Nenhum segredo real no repositório; a semente do administrador fica explícita como variável de ambiente (ADR-0007).
- Superfície pequena: dois containers, nenhum broker (coerente com o ADR-0009), sem cache, sem gateway.

### Negativas

- **Paridade limitada com produção**: app em container, *reverse proxy*, TLS e variáveis de ambiente de produção ficam fora do que se exercita localmente; problemas desse tipo só aparecem quando existir ambiente de produção. *(Resolvida em parte pelo ADR-0016: app em container e *reverse proxy* passaram a ser exercitados no ambiente local; TLS, segredos de produção e provedor continuam fora.)*
- **Docker é pré-requisito de desenvolvimento** na máquina (inclusive Windows); sem ele a suíte de integração não roda e a falha fica invisível até o PR (ADR-0011).
- **Senha de dev fixa no arquivo de composição**: deliberada para conveniência, mas exige a disciplina de nunca copiá-la para outro ambiente — risco de vazamento por descuido é real e precisa constar na revisão de segurança.
- Duas máquinas com o mesmo `container_name` e as mesmas portas fixas conflitam com outros projetos locais que usem 5432/1025/8025; a troca de porta é por override local, não por edição do arquivo compartilhado.
- Dado persistente em volume nomeado pode esconder um bug de migration: é preciso reaplicar migrations a partir de volume limpo de tempos em tempos (e isso deve estar no portão, via Testcontainers com banco vazio).
- Mailpit não simula *bounce*, throttling nem falha de autenticação do provedor; os cenários de falha de envio do ADR-0009 têm que ser provocados em teste, não observados no dev.
- A escolha de produção continua aberta, e o ADR-0005 tem uma **condição de validade** dependente dela.

## Impactos nas Histórias de Usuário

| HU | Impacto do ambiente local |
|---|---|
| HU-001 | Nenhum (HU de cliente); apenas o `ng serve` no host |
| HU-002 | E-mail de recuperação visualizado na UI do Mailpit em segundos — desenvolve-se e testa-se o link único sem provedor (critério 3 e sugestão da HU) |
| HU-003 | Idem para o profissional; a conta pendente é verificada direto no Postgres de dev |
| HU-005 | Comunica a rejeição pelo mesmo captador; o primeiro `admin` vem da variável de ambiente de seed, sem o qual a fila não tem como ser exercitada localmente |
| HU-006 | Busca exercitada sobre dados reais no Postgres com os índices da migration (Premissa V) |
| HU-007 | Grade, duração e exceções sobrevivem entre execuções pelo volume persistente — necessário para depurar cálculo de horários livres com datas específicas |
| HU-008 | A restrição de não-conflito existe no banco de dev, então a disputa de horário pode ser reproduzida localmente (com dois navegadores) antes de virar teste de integração |
| HU-010 | Atomicidade da remarcação observável no banco de dev |
| HU-011 | Confirmação, lembrete de 24h e aviso de cancelamento vistos no Mailpit, com `timeout`/falha de SMTP provocável parando o container |
| HU-012 / HU-013 / HU-014 / HU-015 | Dado clínico de teste fica apenas no volume local (LGPD: sem dado real em dev); a autorização por vínculo é verificada com contas semeadas no banco de dev |

## Referências

- `infra/docker-compose.yml` — o ambiente materializado por este ADR (não reescrito aqui)
- `docs/engenharia/constitution.md` — Premissas II, VI, VII, IX
- `.ape/config.yaml` — `ambiente_local: docker-compose-dev`, `infra_dev: postgres17 + mailpit`
- ADR-0004 (engine), ADR-0005 (`btree_gist` por migration e a condição de produção), ADR-0007 (seed do admin), ADR-0009 (SMTP), ADR-0011 (mesma imagem no Testcontainers)
