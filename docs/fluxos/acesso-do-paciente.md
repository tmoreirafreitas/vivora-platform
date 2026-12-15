# Fluxo — Acesso do paciente (HU-002 AC3/AC4)

**Atualizado:** 2026-12-10 · **Território:** `ape-docs` · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Identity/`, `VIVORA_SERVICE/src/Application/Identity/UseCases/Authenticate.cs`, `VIVORA_SERVICE/src/Api/Security/AuthRateLimiting.cs` e os testes de integração — descreve o código **implementado**.

> Login com BCrypt e emissão de sessão pelo modelo do ADR-0007 (D11): access JWT curto no corpo da resposta, refresh opaco rotativo só em cookie `HttpOnly`. Requisitos vinculantes: SEG-A01–A12 (`arquitetura/estrategia-de-seguranca.md`).

```mermaid
sequenceDiagram
    actor P as "Paciente"
    participant SPA as "SPA (/acesso)"
    participant API as "POST /api/identidade/sessoes"
    participant DB as "PostgreSQL"

    P->>SPA: "e-mail + senha"
    SPA->>API: "login"
    Note over API: "teto por IP (20/h, 429 de transporte) e portao da conta: 5 falhas em 15min"
    API->>DB: "busca por e-mail normalizado"
    Note over API: "BCrypt roda SEMPRE - contra o hash real, ou contra hash dummy se a conta nao existe (tempo igual, sem enumeracao)"
    alt "credenciais corretas"
        API->>DB: "novo elo de refresh (+ upgrade de hash se custo < politica, mesma transacao)"
        API-->>SPA: "200 {accessToken, tokenType, expiresIn, usuario} + Set-Cookie vivora_refresh"
        SPA-->>P: "autenticado: cabecalho muda e /minha-conta abre"
    else "senha errada OU conta inexistente"
        API-->>SPA: "422 type=credenciais-invalidas (UM erro generico, sem campo)"
    else "conta bloqueada (5 falhas em 15min)"
        API-->>SPA: "429 type=login-bloqueado + Retry-After"
    end
```

## Regras que o fluxo aplica

- **Sem enumeração de conta** (SEG-A11): senha errada e conta inexistente produzem **o mesmo** `credenciais-invalidas` genérico, sem `field`; o BCrypt roda contra um **hash dummy** quando a conta não existe, para o tempo de resposta não denunciar.
- **Upgrade de hash** (SEG-A02): se `NeedsRehash` (custo gravado < custo da política), o hash é regravado na mesma transação do login.
- **Dois portões anti-força-bruta** (SEG-A12): teto por IP no rate limiter nativo do ASP.NET Core (`Auth:RateLimit:RequestsPerIpPerHour` = 20 → `429` de transporte) **e** portão por conta (`login-bloqueado` com `Retry-After`, 5 falhas em 15 min).
- **Nenhuma credencial ou e-mail completo vai para log** (Premissa VI).

## Contrato (espelha `IdentityEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** — `type` = código estável, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`; status pela classe do erro (ADR-0008 regra 6).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/identidade/sessoes` | — | `200` sessão + cookie `vivora_refresh` | `400` validação · `422 credenciais-invalidas` · `429 login-bloqueado` (+`Retry-After`) · `429` de transporte (por IP) |

## Sessão no frontend

A tela usa `SessionService.adoptSession` (access só em Signals). O `authInterceptor` anexa `Authorization: Bearer` apenas em URLs do prefixo `API_URL`; o `authGuard` ainda não intervém aqui — visitante em `/acesso` é o estado esperado.

**Fluxos irmãos:** [cadastro-de-paciente.md](cadastro-de-paciente.md) · [renovacao-e-logout-de-sessao.md](renovacao-e-logout-de-sessao.md) · [recuperacao-de-acesso.md](recuperacao-de-acesso.md)
