# Fluxo — Disponibilidade de atendimento (HU-007)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Availability/Endpoints/AvailabilityEndpoints.cs`, `VIVORA_SERVICE/src/Application/Availability/UseCases/`, `VIVORA_SERVICE/src/Domain/Availability/` (grade, duracao, excecoes e a calculadora de horarios livres), `VIVORA_CLIENT/src/app/features/disponibilidade/` e os testes de integracao — descreve o codigo **implementado**, nao o planejado.

> O profissional publica a grade semanal recorrente e a duracao de cada atendimento, bloqueia dias ou horarios pontuais (folga, feriado ou bloqueio manual) e remove o bloqueio quando o periodo volta a valer. Os horarios livres dos pacientes sao **calculados na leitura** a partir dessa intencao — nao existe tabela de horarios materializada (ADR-0006).

```mermaid
sequenceDiagram
    actor P as "Profissional"
    actor V as "Paciente ou visitante"
    participant SPA as "SPA (tela de disponibilidade)"
    participant API as "API Availability"
    participant DB as "PostgreSQL"
    P->>SPA: "dias faixas e duracao da grade"
    SPA->>API: "PUT /api/profissionais/minha-disponibilidade"
    API->>DB: "configuracao e faixas substituidas na mesma transacao"
    API-->>SPA: "200 disponibilidade atualizada"
    P->>SPA: "periodo e tipo do bloqueio"
    SPA->>API: "POST /api/profissionais/minhas-excecoes (relógio local)"
    API->>DB: "periodo convertido para UTC no fuso do profissional"
    alt "periodo com consultas marcadas"
        API-->>SPA: "409 aviso para cancelar as consultas antes"
    else "periodo livre"
        API-->>SPA: "201 bloqueio criado"
    end
    V->>API: "GET horarios-livres do profissional publicado"
    API->>DB: "grade excecoes e consultas da janela"
    API-->>V: "200 horarios livres calculados e paginados"
```

## Regras que o fluxo aplica

- **Grade semanal recorrente + duração** (critério 1): para cada dia da semana (ISO-8601, 1 = segunda … 7 = domingo) valem zero ou mais faixas de relógio local; a duração padrão do atendimento (1–480 minutos, ambiente de 30 quando nunca configurada) recorta cada faixa em horários livres. O restante menor que a duração ao fim de uma faixa é descartado — não vira horário parcial.
- **Regras do conjunto devolvem erro tipado**: faixas do mesmo dia não se sobrepõem e a duração precisa caber na menor faixa (ADR-0006 item 8). Salvar substitui grade e duração numa transação só; lista vazia significa semana sem atendimento.
- **Editar vale para o futuro e preserva consultas** (critério 5): salvar uma nova grade nunca cancela, move ou altera consulta já marcada — inclusive se ela ficou fora da nova grade. A nova grade vale para os horários ainda livres.
- **Exceções pontuais em relógio local**: o bloqueio chega como início/fim locais e é convertido para UTC no timezone IANA do profissional (padrão `America/Sao_Paulo`, somente leitura nesta entrega). Cobre o dia inteiro ([00:00, 00:00 do dia seguinte)), um horário parcial e vários dias num único intervalo. Tipos: `day_off` (folga), `holiday` (feriado manual) e `block` (bloqueio).
- **Bloqueio recusado com aviso** (critério 3): exceção sobreposta a outra exceção do profissional é conflito; período já encerrado é erro de validação; e período com consultas marcadas — lidas pelo contrato do módulo Scheduling — é recusado com a orientação de cancelar as consultas afetadas antes. A exceção nunca cancela consulta sozinha. Desde a HU-008 o contrato lê as consultas reais de pé (tabela `appointments`, módulo Scheduling) — antes disso devolvia vazio porque nenhuma consulta podia existir.
- **Remover reabre** (critério 4): excluir a exceção devolve os horários do período à leitura de livres. Exceção de outro profissional e exceção inexistente devolvem o mesmo erro, sem revelar existência. A listagem do dono é paginada (padrão 10, máximo 100, ordenada pelo início) e separada da disponibilidade — coleção não mora embutida no agregado.
- **Horários livres só para publicados**: credenciamento aprovado + perfil completo (a mesma política do perfil público e da busca). Não publicado ou inexistente devolve o mesmo 404, sem revelar cadastro ou situação. A janela é limitada pelo horizonte visível — 60 dias à frente por configuração (`Disponibilidade:HorizonteDias`) — e a página segue a Premissa V (padrão 10, máximo 100, ordenação determinística por início). Janela além do horizonte é limitada; página vazia é resultado válido, nunca erro.
- **Configurar em qualquer situação**: profissional pendente, aprovado ou rejeitado pode preparar grade e bloqueios (como já ocorre no perfil); o que a aprovação libera é a visibilidade pública dos horários.

## Contrato (espelha `AvailabilityEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}` (ADR-0008 regra 6).

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/minha-disponibilidade` | papel profissional (dono pelo JWT) | `200 {duracaoMinutos, fuso, faixas[{id, diaSemana, inicio, fim}]}` | `401`/`403` do transporte |
| `GET /api/profissionais/minhas-excecoes?pagina=&tamanhoPagina=` | papel profissional (dono pelo JWT) | `200 {itens[{id, tipo, inicio, fim, motivo}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` (só bloqueios que ainda não terminaram, do início mais próximo em diante) | `401`/`403` do transporte · `400 paginacao-invalida` |
| `PUT /api/profissionais/minha-disponibilidade` `{duracaoMinutos, faixas[{diaSemana, inicio, fim}]}` | papel profissional | `200` disponibilidade atualizada | `400 validacao-de-campo` · `422 faixa-sobreposta` (field `faixas`) · `422 duracao-maior-que-a-menor-faixa` (field `duracaoMinutos`) |
| `POST /api/profissionais/minhas-excecoes` `{tipo, inicioLocal, fimLocal, motivo}` | papel profissional | `201 {id, tipo, inicio, fim, motivo}` | `400 validacao-de-campo` · `400 excecao-no-passado` · `400 horario-local-invalido` · `400 periodo-invalido` · `409 excecao-sobreposta` · `409 periodo-com-consultas` |
| `DELETE /api/profissionais/minhas-excecoes/{id}` | papel profissional (dono) | `204` | `404 excecao-nao-encontrada` (inexistente ou de outro profissional) |
| `GET /api/profissionais/{id}/horarios-livres?inicio=&fim=&pagina=&tamanhoPagina=` | — (anônima) | `200 {itens[{inicio, fim}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `404 perfil-nao-encontrado` · `400 paginacao-invalida` · `400 periodo-invalido` |

Parâmetros da leitura pública: `inicio`/`fim` absolutos (UTC) opcionais — sem eles, a janela vai de agora ao fim do horizonte; antes de agora é limitada a agora, além do horizonte é limitada ao horizonte final. `inicio`/`fim` em relógio local não valem aqui: a janela é de instantes, porque é neles que exceções e consultas vivem. A duração vigente no agendamento será congelada na consulta (HU-008) — mudar a configuração depois não reescreve o passado.

## Telas

- **Minha disponibilidade** (`/minha-conta/disponibilidade`, autenticada): o fuso aparece em leitura logo abaixo do título; a grade é editável dia a dia (adicionar/remover faixas "De/até", duração em um campo próprio) com um único "Salvar grade"; abaixo, o formulário de bloqueio (tipo, início, fim, motivo opcional) e a lista paginada de bloqueios futuros com tipo, período já no fuso, botão de remover e "Mostrar mais bloqueios" quando há próxima página. A falha ao carregar os bloqueios tem aviso e nova tentativa próprios, sem derrubar a grade já carregada. O link mora em "Minha conta", visível só para o papel profissional.
- **Estados**: carregando; falha de carregamento com nova tentativa nomeada; semana sem atendimento indicada por dia ("Sem atendimento neste dia"); nenhum bloqueio futuro com orientação para bloquear; erro do servidor no campo correspondente (duração, faixas, período do bloqueio) e no aviso do formulário (conflito com consultas, com a orientação de cancelar antes); sucesso nomeado com a mesma terminologia da ação ("Grade salva", "Bloqueio criado"). Conta de paciente que abre a rota vê o aviso de área do profissional, sem nenhuma chamada de configuração.

**Fluxos irmãos:** [perfil-publico-do-profissional.md](perfil-publico-do-profissional.md) · [busca-de-profissionais.md](busca-de-profissionais.md)
