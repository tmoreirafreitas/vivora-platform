# Fluxo — Recuperação de acesso (HU-002 AC5)

**Atualizado:** 2026-12-10 · **Território:** `ape-docs` · **Fonte da verdade:** `VIVORA_SERVICE/src/Application/Identity/UseCases/RequestPasswordRecovery.cs`, `.../UseCases/ResetPassword.cs`, `VIVORA_SERVICE/src/Infrastructure/Notifications/Workers/EmailDeliveryWorker.cs`, `VIVORA_CLIENT/src/app/features/auth/` e os testes de integração — descreve o código **implementado**.

> Link de redefinição por **outbox transacional + worker SMTP** do ADR-0009 (o mesmo canal da HU-011, adiantado pela HU-002). Token: opaco de CSPRNG, **uso único**, TTL **30 min** (`Auth:Jwt:PasswordResetMinutes`), gravado **só como hash** (SEG-A13).

```mermaid
sequenceDiagram
    actor P as "Paciente"
    participant SPA as "SPA (/recuperar-acesso)"
    participant API as "POST /api/identidade/recuperacao"
    participant DB as "PostgreSQL"
    participant W as "EmailDeliveryWorker (15s)"
    participant SMTP as "SMTP (Mailpit em dev)"
    participant R as "SPA /redefinir-acesso/:token"

    P->>SPA: "e-mail"
    SPA->>API: "solicitacao"
    API->>DB: "token (so HASH, janela de 30min) + outbox notifications(payload=capacidade do link) - MESMA transacao"
    API-->>SPA: "202 vazio - IGUAL para e-mail existente ou nao (SEG-A11)"
    SPA-->>P: "pedido recebido (nunca revela se o e-mail existe)"
    W->>DB: "lote pending/failed - revalida hash e janela antes de enviar"
    W->>SMTP: "link {Email:ClientBaseUrl}/redefinir-acesso/{token}"
    W->>DB: "payload LIMPO apos envio + status sent (backoff 1,5,15,60 min ate 5 tentativas)"
    P->>R: "clica no link (token na ROTA - proibido em query-string, SEG-L06)"
    R->>API: "POST /api/identidade/recuperacao/redefinicao {email, token, senha}"
    alt "token valido e ainda nao usado"
        API->>DB: "nova senha + used_at + REVOGA as sessoes do usuario (mesma transacao)"
        API-->>R: "204"
        R-->>P: "nova senha definida - volta para /acesso"
    else "token desconhecido, usado, expirado ou forjado"
        API-->>R: "401 type=token-invalido (UM erro generico, SEG-A13)"
    else "senha nova igual a atual (o token NAO e consumido)"
        API-->>R: "422 type=senha-igual-atual, field=Senha (SEG-A14)"
    end
```

## Regras que o fluxo aplica

- **Resposta uniforme (SEG-A11):** `202` vazio para e-mail existente ou não — a superfície não revela quem tem conta no VIVORA. O mesmo vale para `token-invalido`: origem diferente, mesma resposta.
- **Nova solicitação revoga o token anterior** (SEG-A13): nunca convivem dois links válidos para a mesma conta.
- **Revogação em cascata (SEG-A10):** concluir a redefinição derruba as sessões (refresh) da conta — quem teve a senha comprometida remove o acesso do atacante de uma vez.
- **`senha-igual-atual` não consome o token** (SEG-A14): o link continua válido para uma nova tentativa; a redefinição anônima exige **token**, nunca "nova senha" sem prova de identidade.
- **Link nunca chega quebrado:** o worker revalida hash, `used_at` e a janela antes de disparar, e **limpa o `payload`** após o envio (o valor opaco não fica parado na fila — ADR-0009 item 9; o banco guarda só o hash em `password_reset_tokens`).
- **Sem dado clínico ou credencial no corpo do e-mail nem nos logs** (Premissa VI, SEG-L07).

## Contrato (espelha `IdentityEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`type` = código estável, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`). Convenção do campo: erro de **validação** traz o nome da propriedade do contrato (`Email`, `Token`, `Senha`); erro de **negócio** traz o campo em minúsculas (`email`) ou nenhum campo, quando a resposta não deve apontar entrada (SEG-A11).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/identidade/recuperacao` | — | `202` vazio (sempre igual) | `400` validação de formato (`Email`) · `429` de transporte (rate limit por IP, SEG-A12) |
| `POST /api/identidade/recuperacao/redefinicao` | — | `204` vazio | `400` validação (campos `Email`/`Token`/`Senha`, senha 10–128) · `401 token-invalido` · `422 senha-igual-atual` (field `Senha`) |

## Tela no frontend

`/redefinir-acesso/:token` recebe o token **na rota** (SEG-L06) e trata cada código como **estado de tela** — sem `try/catch` de negócio (Premissa X). Depois do `204`, a tela confirma e devolve o usuário a `/acesso`; um `token-invalido` mostra a orientação de pedir um novo link.

**Fluxos irmãos:** [cadastro-de-paciente.md](cadastro-de-paciente.md) · [acesso-do-paciente.md](acesso-do-paciente.md) · [renovacao-e-logout-de-sessao.md](renovacao-e-logout-de-sessao.md)
