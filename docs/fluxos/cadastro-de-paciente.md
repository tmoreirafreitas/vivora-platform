# Fluxo — Cadastro de paciente (HU-002 AC1/AC2)

**Atualizado:** 2026-12-10 · **Território:** `ape-docs` · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Identity/`, `VIVORA_SERVICE/src/Application/Identity/`, `VIVORA_CLIENT/src/app/features/auth/` e os testes de integração — descreve o código **implementado**, não o planejado.

> Conta de paciente criada sem confirmação de e-mail (decisão de produto da HU-002) e com **sessão imediata**: a resposta de cadastro já emite a sessão do ADR-0007. Modelo de sessão completo em [renovacao-e-logout-de-sessao.md](renovacao-e-logout-de-sessao.md).

```mermaid
sequenceDiagram
    actor P as "Paciente"
    participant SPA as "SPA (/cadastro/paciente)"
    participant API as "POST /api/identidade/pacientes"
    participant DB as "PostgreSQL"

    P->>SPA: "nome, e-mail, senha (10-128)"
    SPA->>API: "cadastro"
    API->>DB: "INSERT users + patients + refresh_tokens - MESMA transacao"
    alt "e-mail ja em uso (verificacao ou ux_users_email na corrida)"
        API-->>SPA: "409 problem+json type=email-duplicado"
        SPA-->>P: "campo e-mail: oriente entrar ou recuperar"
    else "sucesso"
        API-->>SPA: "201 {accessToken, tokenType, expiresIn, usuario} + Set-Cookie vivora_refresh"
        SPA->>SPA: "adoptSession - access so em Signals, estado 'authenticated'"
        SPA-->>P: "dentro da plataforma (/minha-conta), sem e-mail de confirmacao"
    end
```

## Regras que o fluxo aplica

- **Normalização do e-mail** (trim + minúsculas) é do caso de uso; a borda (FluentValidation) só recusa formato inválido → `400` com `errors[]` por campo.
- **`email-duplicado` sai dos dois caminhos** — verificação antecipada **e** violação de `ux_users_email` na corrida entre requisições simultâneas, com o mesmo erro tipado e rollback automático (SEG-A11: revelar e-mail duplicado é permitido **só** no cadastro, compensado pelo rate limit).
- **`users` + tabela-âncora `patients` + o primeiro elo da cadeia de refresh** nascem na mesma transação (DER §1.1–§1.9).
- **Nenhum e-mail é disparado aqui** — o outbox desta HU só atende a recuperação ([recuperacao-de-acesso.md](recuperacao-de-acesso.md)).

## Contrato (espelha `IdentityEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`; o status vem da classe do erro (ADR-0008 regra 6). Convenção do campo: erro de **validação** traz o nome da propriedade do contrato (`Nome`, `Email`, `Senha`); erro de **negócio** traz o campo em minúsculas (`email`). Máquina: OpenAPI em `/openapi/v1.json`, navegável no dev pelo Scalar (`/scalar`).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/identidade/pacientes` | — | `201` sessão + cookie `vivora_refresh` | `400` validação (campos `Nome`/`Email`/`Senha`) · `409 email-duplicado` (field `email`) |
| `Auth:RateLimit` (por IP) | — | — | `429` de transporte (limite por IP, SEG-A12) |

Validações da borda: nome não vazio; e-mail em formato conservador; senha **10–128** caracteres — a mesma régua no formulário (`cadastro-paciente.ts`) e no validator (SEG-A16).

## Sessão no frontend

`SessionService.adoptSession` guarda o access token **só em Signals** (nunca storage/URL — SEG-A04/A05) e o refresh vive apenas no cookie `HttpOnly`. A tela de cadastro trata o `ProblemDetails` como **estado de tela** (sem `try/catch` de negócio — Premissa X).

**Fluxos irmãos:** [acesso-do-paciente.md](acesso-do-paciente.md) · [renovacao-e-logout-de-sessao.md](renovacao-e-logout-de-sessao.md) · [recuperacao-de-acesso.md](recuperacao-de-acesso.md)
