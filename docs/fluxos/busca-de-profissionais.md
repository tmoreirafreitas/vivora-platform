# Fluxo — Busca de profissionais por especialidade (HU-006)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Profiles/Endpoints/ProfessionalEndpoints.cs`, `VIVORA_SERVICE/src/Application/Profiles/UseCases/BuscarProfissionais.cs`, `VIVORA_SERVICE/src/Infrastructure/Profiles/Repositories/ProfessionalSearchRepository.cs`, `VIVORA_CLIENT/src/app/features/busca/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O paciente ou o visitante busca profissionais **publicados** (aprovados + completos, regra R09) pela especialidade obrigatória e refina por um único termo de cidade ou região, casado por token via full-text search. A rota é anônima — vitrine do produto: o login só é exigido ao agendar (HU-008).

```mermaid
sequenceDiagram
    actor V as "Paciente ou visitante"
    participant SPA as "SPA (tela de busca)"
    participant API as "API Profiles"
    participant DB as "PostgreSQL"
    V->>SPA: "especialidade escolhida e cidade ou regiao"
    SPA->>API: "GET /api/profissionais/busca?especialidadeId=... (sem sessao)"
    alt "sem especialidade"
        API-->>SPA: "400 problem+json type=especialidade-obrigatoria"
        SPA-->>V: "escolha uma especialidade para buscar"
    else "especialidade informada"
        API->>DB: "publicados da especialidade em nome A-Z paginados"
        alt "termo de localidade informado"
            API->>DB: "full-text por token sobre cidade + regiao (indice GIN)"
        end
        API-->>SPA: "200 pagina de profissionais"
        SPA-->>V: "cartoes com link para a pagina publica do perfil"
    end
```

## Regras que o fluxo aplica

- **Especialidade obrigatória**: é o ponto de partida da busca — sem ela, a tela pede a escolha antes de consultar e o endpoint responde o erro tipado. A localidade é refinamento opcional.
- **Só publicados, definição única** (R09): credenciamento aprovado, local cadastrado e especialidade vinculada — a mesma política do perfil público, traduzida para a consulta paginada na origem. Pendente, rejeitado ou incompleto nunca compõe o resultado (critério 4), e quem atende várias especialidades aparece na busca de cada uma (critério 3).
- **Localidade por token** (ADR-0015): um termo casa cidade **ou** região por full-text search — todos os lexemes exigidos, com raiz morfológica em português e acento dobrado dos dois lados ("sao paulo" encontra "São Paulo"; "dourado" encontra "Dourados"; trecho interno de token não casa). O suporte é o índice GIN sobre a expressão de texto, declarado na migration da busca.
- **Público mínimo**: identificador, nome, especialidades e local — o mesmo mínimo do perfil público (HU-004), mais o id que liga à página do profissional. E-mail, conselho, registro e qualquer dado clínico nunca saem neste contrato.
- **Ordem e página estáveis** (Premissa V): nome de exibição A–Z com desempate pelo identificador, página padrão 10 e teto 100 validados no servidor. Nada encontrado é **página vazia válida** com metadados — nunca erro (critério 6).

## Contrato (espelha `ProfessionalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}` (ADR-0008 regra 6).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/busca?especialidadeId=&localidade=&pagina=&tamanhoPagina=` | — (anônima) | `200 {itens[{profissionalId, nome, especialidades[], local}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `400 especialidade-obrigatoria` (field `especialidadeId`) · `400 paginacao-invalida` |

Parâmetros: `especialidadeId` (obrigatório, id do catálogo), `localidade` (opcional; em branco é ausência de refinamento), `pagina` (padrão 1) e `tamanhoPagina` (padrão 10, máximo 100). Especialidade inexistente no catálogo não é erro: simplesmente não há publicado que a atenda — página vazia.

## Telas

- **Busca** (`/busca`, anônima): seletor alimentado pelo catálogo público, campo "Cidade ou região" e botão Buscar. Antes da primeira busca, a tela orienta a escolher a especialidade; buscando sem escolhê-la, o erro aparece junto ao campo. Resultados renderizam no mesmo cartão do perfil público, com "Ver perfil de …" ligando à página pública — o visitante navega livremente até o agendamento pedir login (critério 5).
- **Estados**: carregando; vazio com orientação para ajustar especialidade ou cidade/região (critério 6); falha de conexão ou do catálogo com nova tentativa nomeada; paginação anterior/próxima com "Página X de N" quando há mais de uma página. O link "Buscar profissionais" mora no cabeçalho, visível a visitante e autenticados.

**Fluxos irmãos:** [perfil-publico-do-profissional.md](perfil-publico-do-profissional.md) · [validacao-de-profissionais.md](validacao-de-profissionais.md)
