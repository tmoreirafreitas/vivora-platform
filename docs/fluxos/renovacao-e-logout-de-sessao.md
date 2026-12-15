# Fluxo — Renovação e logout de sessão (HU-002 / ADR-0007 · D11)

**Atualizado:** 2026-12-10 · **Território:** `ape-docs` · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Identity/Endpoints/IdentityEndpoints.cs`, `VIVORA_SERVICE/src/Application/Identity/UseCases/` (`RefreshSession`), `VIVORA_SERVICE/src/Application/Identity/Policies/` (`SessionPolicy`), `VIVORA_CLIENT/src/app/core/auth/` e os testes de integração — descreve o código **implementado**.

> Modelo de sessão: access JWT curto (≤ 15 min, `Auth:Jwt:AccessTokenMinutes`) **só em memória** no cliente; refresh opaco de 30 dias (`Auth:Jwt:RefreshTokenDays`) **somente** em cookie `HttpOnly`, **rotativo** a cada renovação. Requisitos: SEG-A03–A10 e SEG-A17.

```mermaid
sequenceDiagram
    participant SPA as "SPA (SiteHeader / authGuard)"
    participant API as "POST /api/identidade/sessoes/renovacao"
    participant DB as "PostgreSQL"

    SPA->>SPA: "bootstrap(): estado 'loading', single-flight por aba + Web Locks entre abas"
    SPA->>API: "X-Vivora-CSRF presente (cookie HttpOnly dirige, access nao e enviado)"
    alt "cookie valido e dentro da janela de 30 dias"
        API->>DB: "ROTACAO - elo apresentado revogado com replaced_by_id apontando para o novo elo (mesma transacao)"
        API-->>SPA: "200 nova sessao + Set-Cookie (refresh novo)"
        SPA->>SPA: "authenticated, BroadcastChannel difunde para as outras abas"
    else "elo ja revogado reapareceu (indicio de roubo)"
        API->>DB: "revoga a FAMILIA inteira da cadeia + WARNING de seguranca (sem o token no log)"
        API-->>SPA: "401 type=sessao-reutilizada"
    else "fora da janela / cookie ausente / hash desconhecido"
        API-->>SPA: "401 type=sessao-expirada | sessao-invalida (generico, anti-sondagem)"
    end
    SPA->>SPA: "falha => estado 'anonymous' (se uma sessao assumida venceu a corrida, ela e mantida)"
```

## Regras que o fluxo aplica

- **Anti-CSRF (SEG-A17):** `renovacao` e `sair` exigem o header custom `X-Vivora-CSRF` preenchido — ausente ou em branco é `400 type=csrf-header-ausente` **antes** de consumir qualquer token. O valor não é segredo: o portão é a **presença** do header (uma página externa não anexa header custom em requisição cross-origin), e o cookie é `SameSite=Strict`.
- **Cookie com escopo mínimo:** `vivora_refresh` é `HttpOnly` + `Secure` + `SameSite=Strict` + **`Path=/api/identidade/sessoes`** — só as rotas de sessão recebem o cookie.
- **Rotação e família (SEG-A06/A07):** o elo apresentado é revogado com `replaced_by_id` apontando para o novo, na mesma transação; um elo revogado que reaparece derruba **toda a cadeia** e gera log de segurança com id de usuário/sessão e correlation id — nunca o token.
- **Falha técnica não é erro de sessão:** indisponibilidade do banco não queima o refresh (o cliente pode tentar de novo), e o `401` de sessão permanece genérico.
- **Corrida de arranque:** `bootstrap()` descarta o estado no `401` **só se ainda não houver sessão assumida** — login que aconteceu durante o voo da renovação vence.

## Logout real (SEG-A09)

`POST /api/identidade/sessoes/sair` (com o header CSRF) revoga o elo no banco, expira o cookie e devolve **`204` idempotente** — funciona mesmo com o access expirado, porque a autoridade é o cookie. A SPA descarta o estado local **mesmo se** a revogação falhar, e navega para `/`.

## Contrato (espelha `IdentityEndpoints.cs`)

| Método / caminho | Protegido | CSRF | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|---|
| `POST /api/identidade/sessoes/renovacao` | cookie | **sim** | `200` sessão + cookie rotacionado | `400 csrf-header-ausente` · `401 sessao-invalida` / `sessao-expirada` / `sessao-reutilizada` |
| `POST /api/identidade/sessoes/sair` | cookie | **sim** | `204` (cookie expirado) | `400 csrf-header-ausente` |
| `GET /api/identidade/sessoes/atual` | Bearer | — | `200 usuario` | `401` (JwtBearer, `ClockSkew=Zero`) · `401 sessao-invalida` |

JWT validado com assinatura obrigatória, `exp`/`iss`/`aud` conferidos e `alg: none` rejeitado (SEG-A04); claims mínimas — sem e-mail, nome ou dado clínico (SEG-A03).

## Sessão no frontend (`core/auth/`)

- `SessionService`: signals `state` (`loading | authenticated | anonymous`), `user` e `accessToken` — o access **nunca** toca `localStorage`, `sessionStorage` nem a URL (SEG-A04/A05). `bootstrap()` é o único arranque (idempotente, single-flight por aba), `adoptSession` atende cadastro/login e `logout` revoga e descarta sempre.
- `authGuard`: espera o arranque e devolve anônimo a `/acesso` (rota `minha-conta` protegida); `authInterceptor` só anexa o Bearer no prefixo da API.
- **Ponte entre abas:** `BroadcastChannel` difunde sessão renovada/descartada e **Web Locks** garante uma renovação por vez entre abas — com refresh rotativo, duas renovações simultâneas revogariam a família inteira.
- **Origem:** em dev a SPA chama `/api` mesma-origem (proxy `VIVORA_CLIENT/proxy.conf.json` → `:5000`); CORS restrito por configuração (`Cors:AllowedOrigins`, SEG-E01).

**Fluxos irmãos:** [cadastro-de-paciente.md](cadastro-de-paciente.md) · [acesso-do-paciente.md](acesso-do-paciente.md) · [recuperacao-de-acesso.md](recuperacao-de-acesso.md)
