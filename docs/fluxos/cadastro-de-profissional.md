# Fluxo — Cadastro e credenciamento do profissional (HU-003)

**Atualizado:** 2026-12-10 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Profiles/`, `VIVORA_SERVICE/src/Api/Catalog/`, `VIVORA_SERVICE/src/Application/Profiles/`, `VIVORA_CLIENT/src/app/features/auth/cadastro-profissional/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O profissional cria a conta com dados pessoais, registro no conselho e especialidades do catálogo fixo. A conta nasce **pendente de validação** e já utilizável — sessão imediata igual à do paciente — mas o perfil só aparece na busca depois da aprovação do administrador (HU-005/HU-006). A publicação é **derivada** do status aprovado (DER, vista `v_published_professional_search`), nunca uma flag no cadastro.

```mermaid
sequenceDiagram
    actor P as "Profissional"
    participant SPA as "SPA (/cadastro/profissional)"
    participant CAT as "GET /api/catalogo/especialidades"
    participant API as "POST /api/profissionais"
    participant DB as "PostgreSQL"

    SPA->>CAT: "carrega o catalogo ao abrir a tela"
    CAT-->>SPA: "200 pagina de especialidades ativas"
    P->>SPA: "dados pessoais, conselho, registro e especialidades escolhidas"
    SPA->>API: "cadastro"
    API->>DB: "valida especialidades ativas no catalogo"
    API->>DB: "INSERT users + professionals + refresh + credenciamento pending + vinculos + envio - MESMA transacao"
    alt "e-mail ja em uso (verificacao ou ux_users_email na corrida)"
        API-->>SPA: "409 problem+json type=email-duplicado"
        SPA-->>P: "campo e-mail: oriente entrar ou recuperar"
    else "especialidade fora do catalogo ativo"
        API-->>SPA: "422 problem+json type=especialidade-invalida"
        SPA-->>P: "grupo de especialidades marcado para correcao"
    else "sucesso"
        API-->>SPA: "201 {accessToken, tokenType, expiresIn, usuario} + Set-Cookie vivora_refresh"
        SPA->>SPA: "adoptSession - access so em Signals"
        SPA-->>P: "dentro da plataforma com aviso de pendencia (/minha-conta)"
    end
```

## Regras que o fluxo aplica

- **Conta e credenciamento em módulos distintos, uma transação só** (ADR-0001, HU-003): o caso de uso mora em Profiles e provisiona conta + âncora + sessão pelo contrato do Identity; credenciamento `pending`, vínculos com o catálogo e o primeiro envio de credenciamento são escritos por Profiles. Falhou qualquer escrita, nada fica gravado.
- **Pendente usa tudo, exceto aparecer na busca.** Login, renovação, sessão atual e recuperação funcionam normalmente para o profissional pendente (o papel é resolvido pela âncora `professionals` — decisão M4 — nos endpoints de sessão existentes). Só a publicação na busca espera o `approved`.
- **Conselho sem formato e sem unicidade nesta etapa** (decisão de produto, 2026-12-10): nome do conselho e registro são texto livre não vazio — validação de formato é sugestão futura da história e a unicidade do par (conselho, registro) é a pendência P2 do DER, deliberadamente aberta.
- **Catálogo fixo semente de 12 especialidades** (rol inicial aprovado pelo produto): o endpoint público lista somente ativas, paginado (Premissa V). Ampliações entram por migration nova. Especialidade inexistente ou desativada recusa o cadastro inteiro antes de qualquer escrita.
- **Status visível só para o dono**: o aviso "pendente de validação" vem do endpoint dedicado de Profiles, autenticado com o papel profissional — a sessão de Identity não carrega o credenciamento (fronteira de módulo).

## Contrato (espelha `ProfessionalEndpoints.cs` e `CatalogEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}` (ADR-0008 regra 6). Convenção do campo: validação traz o nome da propriedade (`NomeConselho`, `RegistroConselho`, `Especialidades`); negócio traz o campo em minúsculas (`email`, `especialidades`). Máquina: OpenAPI em `/openapi/v1.json`, navegável no dev pelo Scalar (`/scalar`).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/profissionais` | — (rate limit por IP) | `201` sessão + cookie `vivora_refresh` | `400` validação (campos do pedido) · `409 email-duplicado` (field `email`) · `422 especialidade-invalida` (field `especialidades`) |
| `GET /api/catalogo/especialidades` | — (público) | `200` página `{itens, pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` (padrão 10, máximo 100) | `400 paginacao-invalida` |
| `GET /api/profissionais/credenciamento-atual` | papel `profissional` | `200 {statusCredenciamento, nomeConselho, registroConselho, enviadoEm, motivoRejeicao}` do próprio dono (`motivoRejeicao` só quando rejeitado — HU-005) | `401` sem access · `403` para paciente |

Validações da borda: nome não vazio; e-mail em formato conservador; senha **10–128** caracteres; nome do conselho e registro não vazios (nem só espaços); ao menos uma especialidade — a mesma régua no formulário (`cadastro-profissional.ts`) e no validator.

## Sessão e telas

O login (`POST /api/identidade/sessoes`), a renovação e a sessão atual são os mesmos endpoints da HU-002: o papel emitido no access JWT é o da âncora única da conta. A recuperação de acesso também é a mesma ([recuperacao-de-acesso.md](recuperacao-de-acesso.md)).

```mermaid
stateDiagram-v2
    [*] --> pending: "cadastro do profissional (HU-003)"
    pending --> approved: "analise do administrador (HU-005)"
    pending --> rejected: "analise do administrador (HU-005)"
    rejected --> pending: "reenvio pelo profissional (HU-005)"
```

**Fluxos irmãos:** [cadastro-de-paciente.md](cadastro-de-paciente.md) · [renovacao-e-logout-de-sessao.md](renovacao-e-logout-de-sessao.md) · [recuperacao-de-acesso.md](recuperacao-de-acesso.md)
