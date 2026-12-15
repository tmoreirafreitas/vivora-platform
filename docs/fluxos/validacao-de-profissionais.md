# Fluxo — Validação de cadastros de profissionais (HU-005)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Profiles/Endpoints/CredentialingValidationEndpoints.cs`, `VIVORA_SERVICE/src/Api/Profiles/Endpoints/ProfessionalEndpoints.cs`, `VIVORA_SERVICE/src/Application/Profiles/UseCases/` (`ListarCredenciamentosPendentes`, `AprovarCredenciamento`, `RejeitarCredenciamento`, `ReenviarMeuCredenciamento`, `ObterMeuCredenciamento`), `VIVORA_CLIENT/src/app/features/administracao/` e `VIVORA_CLIENT/src/app/features/conta/minha-conta/` — descreve o código **implementado**, não o planejado.

> O administrador valida os cadastros de profissionais na fila de pendentes: aprovar destrava a publicação do perfil na busca (publicação derivada da HU-004), rejeitar exige um motivo que o profissional lê para corrigir os dados e reenviar. A conta do profissional funciona em qualquer situação — só aparecer na busca espera o `approved`.

```mermaid
sequenceDiagram
    actor A as "Administrador"
    actor P as "Profissional"
    participant SPA as "SPA (/administracao/validacao-de-profissionais)"
    participant API as "API (papel admin)"
    participant DB as "PostgreSQL"

    SPA->>API: "GET fila de pendentes (pagina e tamanhoPagina)"
    API-->>SPA: "200 pagina FIFO com os dados declarados de cada cadastro"
    alt "analise de aprovacao"
        A->>SPA: "aprova o cadastro"
        SPA->>API: "POST aprovar (autor e o sub do JWT)"
        API->>DB: "UPDATE status approved + INSERT analise - MESMA transacao"
        API-->>SPA: "200 credenciamento aprovado"
        SPA-->>A: "item sai da fila com confirmacao nominal"
    else "analise de rejeicao"
        A->>SPA: "rejeita informando o motivo"
        SPA->>API: "POST rejeitar com motivo (obrigatorio, ate 500 caracteres)"
        API->>DB: "UPDATE status rejected + INSERT analise com motivo - MESMA transacao"
        API-->>SPA: "200 credenciamento rejeitado"
        SPA-->>A: "item sai da fila com confirmacao nominal"
    end
    P->>API: "GET credenciamento-atual (motivo da rejeicao vigente)"
    P->>API: "POST reenviar com conselho e registro corrigidos"
    API->>DB: "UPDATE status pending + INSERT novo envio - MESMA transacao"
    API-->>P: "200 credenciamento pendente de novo"
```

## Regras que o fluxo aplica

- **Apenas administradores analisam** (HU-005 AC6): a fila e as expressões de análise exigem a política de papel `admin` na rota; paciente e profissional recebem 403 e quem não tem sessão recebe 401. No banco, a análise aponta para `admins` por FK — só conta com a âncora de administrador registra análise, além da autorização no endpoint.
- **Aprovar publica por derivação** (HU-005 AC2): aprovar muda só o status para `approved` e grava a análise — o perfil aparece na busca porque a publicação é derivada (aprovado + local + ao menos uma especialidade), nunca porque uma flag foi ligada.
- **Rejeição sempre com motivo** (HU-005 AC3): o motivo é obrigatório (400 na borda e CHECK no banco recusam rejeição sem motivo), é exibido ao profissional no `credenciamento-atual` e diz o que corrigir. A aprovação grava a análise sem motivo.
- **Reenvio volta à fila como pendente** (HU-005 AC4): o profissional corrige nome do conselho e registro no reenvio; o cadastro volta a `pending` com um novo envio no histórico append-only e pode ser aprovado ou rejeitado de novo. Especialidades e local já eram editáveis a qualquer momento pelo perfil (HU-004).
- **Pendente e rejeitado usam a plataforma** (HU-005 AC5): login, sessão e recuperação funcionam normalmente nas três situações; só a publicação na busca espera o `approved`.
- **Analisar duas vezes o mesmo ciclo é conflito tipado**: aprovar ou rejeitar credenciamento que não está pendente devolve `409 credenciamento-nao-pendente`; profissional inexistente devolve `404 credenciamento-nao-encontrado`. Reenviar quem não está rejeitado devolve `409 credenciamento-nao-rejeitado`.
- **Primeiro administrador por seed** (ADR-0007, D7): a conta nasce na subida a partir da configuração de ambiente (nome, e-mail e senha), de forma idempotente — sem os valores, nenhum administrador é criado; configuração parcial derruba a subida para o erro operacional aparecer. Não há cadastro público de administrador.
- **Histórico append-only**: cada envio (`credentialing_submissions`) e cada análise (`credentialing_reviews`, com autor e motivo) são linhas novas — o cadastro guarda só a situação vigente, nunca a cópia da última rejeição.

## Contrato (espelha `CredentialingValidationEndpoints.cs` e `ProfessionalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}` (ADR-0008 regra 6).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/administracao/credenciamentos/pendentes?pagina=&tamanhoPagina=` | papel `admin` | `200` página `{itens, pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` em FIFO (mais antigos primeiro) — cada item traz nome, e-mail, conselho, registro, especialidades, envio vigente e total de reenvios | `400 paginacao-invalida` · `401` sem access · `403` para paciente/profissional |
| `POST /api/administracao/credenciamentos/{id}/aprovar` | papel `admin` | `200` credenciamento atualizado (`statusCredenciamento: approved`) | `404 credenciamento-nao-encontrado` · `409 credenciamento-nao-pendente` · `403` para não-admin |
| `POST /api/administracao/credenciamentos/{id}/rejeitar` | papel `admin` | `200` credenciamento atualizado (`statusCredenciamento: rejected`, com o motivo) | `400` validação (motivo vazio ou acima de 500 caracteres) · `404 credenciamento-nao-encontrado` · `409 credenciamento-nao-pendente` |
| `POST /api/profissionais/meu-credenciamento/reenviar` | papel `profissional` (dono pelo JWT) | `200` credenciamento de volta a `pending` com conselho/registro corrigidos | `400` validação (conselho/registro vazios) · `409 credenciamento-nao-rejeitado` · `403` para paciente |
| `GET /api/profissionais/credenciamento-atual` | papel `profissional` | `200 {statusCredenciamento, nomeConselho, registroConselho, enviadoEm, motivoRejeicao}` — `motivoRejeicao` só quando `rejected` | `401` sem access · `403` para paciente |

## Sessão e telas

O administrador entra com a mesma sessão dos demais papéis (o papel emitido no access JWT é o da âncora `admins`) e chega à fila pela rota `/administracao/validacao-de-profissionais`, guardada no cliente para o papel admin — o backend segue autoridade. O profissional vê a situação na própria área (`/minha-conta`): pendente (aviso), rejeitado (motivo + formulário de correção e reenvio) ou aprovado (confirmação).

```mermaid
stateDiagram-v2
    [*] --> pending: "cadastro do profissional (HU-003)"
    pending --> approved: "analise do administrador (HU-005)"
    pending --> rejected: "analise do administrador (HU-005)"
    rejected --> pending: "reenvio pelo profissional (HU-005)"
```

**Fluxos irmãos:** [cadastro-de-profissional.md](cadastro-de-profissional.md) · [perfil-publico-do-profissional.md](perfil-publico-do-profissional.md)
