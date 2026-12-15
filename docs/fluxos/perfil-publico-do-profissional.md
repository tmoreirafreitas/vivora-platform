# Fluxo — Perfil público do profissional (HU-004)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Profiles/`, `VIVORA_SERVICE/src/Application/Profiles/`, `VIVORA_SERVICE/src/Domain/Profiles/ProfessionalLocation.cs`, `VIVORA_CLIENT/src/app/features/perfil/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O profissional configura as especialidades que atende e o seu único local de atendimento. A **publicação é derivada** — cadastro aprovado, local cadastrado e ao menos uma especialidade (regra R09) — e nunca uma flag: perfil incompleto ou não aprovado simplesmente não tem visão pública, e a edição de um perfil já publicado vale imediatamente, sem nova validação.

```mermaid
sequenceDiagram
    actor P as "Profissional"
    actor V as "Paciente ou visitante"
    participant SPA as "SPA (minha-conta/perfil)"
    participant API as "API Profiles"
    participant DB as "PostgreSQL"

    P->>SPA: "especialidades escolhidas e local unico"
    SPA->>API: "PUT /api/profissionais/meu-perfil"
    API->>DB: "valida papel profissional pelo JWT"
    API->>DB: "valida especialidades no catalogo ativo"
    alt "especialidade fora do catalogo ativo"
        API-->>SPA: "422 problem+json type=especialidade-invalida"
        SPA-->>P: "grupo de especialidades marcado para correcao"
    else "sucesso"
        API->>DB: "substitui vinculos e grava o local unico - MESMA transacao"
        API-->>SPA: "200 perfil relido (completo e publicado derivados)"
        SPA-->>P: "perfil salvo e previa atualizada"
    end
    V->>API: "GET /api/profissionais/{id}/perfil-publico (sem sessao)"
    alt "publicado: aprovado + completo"
        API-->>V: "200 {nome, especialidades, local}"
    else "pendente, rejeitado, incompleto ou inexistente"
        API-->>V: "404 problem+json type=perfil-nao-encontrado"
    end
```

## Regras que o fluxo aplica

- **Local único no banco** (DER §1.6): `professional_locations` tem `UNIQUE (professional_id)` e `CHECK` de cidade não vazia — cidade é obrigatória, região e endereço são opcionais. Salvar pela primeira vez cria a linha, salvar de novo atualiza a mesma.
- **Publicação derivada, definição única** (R09): aprovado + local + ao menos uma especialidade, computado na leitura pela política do módulo. Não existe coluna de publicado que possa divergir do credenciamento.
- **Não publicado é indistinguível de inexistente**: pendente, rejeitado, sem local, sem especialidade e id desconhecido devolvem o mesmo 404 tipado — a visão pública não revela a situação do cadastro.
- **Editar em qualquer situação, sem tocar o credenciamento**: pendente já configura o perfil para a aprovação; publicado reflete a edição na hora. Salvar nunca muda o status — quem muda é a análise do administrador (HU-005).
- **As mesmas linhas do cadastro** (DER §1.5): salvar substitui o conjunto completo de vínculos em `professional_specialties` — não há uma lista de cadastro e outra de perfil para divergirem.
- **Público mínimo**: nome de exibição, especialidades e local. E-mail, conselho, registro e qualquer dado clínico nunca saem neste contrato (o nome chega por contrato de leitura do Identity ao Profiles, somente o nome).
- **Especialidade desativada continua nomeando o perfil** (foi escolhida quando estava ativa), mas não pode ser escolhida de novo — a escrita só aceita o catálogo ativo.

## Contrato (espelha `ProfessionalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}` (ADR-0008 regra 6). Convenção do campo: validação traz o nome da propriedade (`Cidade`, `Especialidades`); negócio traz o campo em minúsculas (`especialidades`).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/meu-perfil` | papel `profissional` | `200 {nome, statusCredenciamento, perfilCompleto, publicado, especialidades[], local}` do próprio dono | `401` sem access · `403` para paciente |
| `PUT /api/profissionais/meu-perfil` | papel `profissional` | `200` perfil relido já com os derivados recalculados | `400` validação (cidade ou especialidades) · `422 especialidade-invalida` (field `especialidades`) · `401` · `403` |
| `GET /api/profissionais/{id}/perfil-publico` | — (anônima) | `200 {nome, especialidades[], local}` somente quando publicado | `404 perfil-nao-encontrado` nos demais casos |

Validações da borda: cidade não vazia (nem só espaços); ao menos uma especialidade e teto defensivo de 100 — a mesma régua no formulário (`editar-meu-perfil.ts`) e no validator.

## Telas

- **Edição** (`/minha-conta/perfil`, autenticada): carrega o perfil e o catálogo, salva pelo contrato acima, mostra a situação derivada (completo/publicado) e a **prévia ao vivo** no mesmo cartão da página pública — o dono confere antes de salvar o que o paciente verá. Paciente autenticado que abre a rota vê o aviso de área do profissional (o endpoint também recusa com 403).
- **Pública** (`/profissionais/:id`, anônima): o mesmo cartão com nome, especialidades e local. Não publicado mostra "perfil não encontrado"; falha de conexão oferece nova tentativa.

**Fluxos irmãos:** [cadastro-de-profissional.md](cadastro-de-profissional.md) · [acesso-do-paciente.md](acesso-do-paciente.md)
