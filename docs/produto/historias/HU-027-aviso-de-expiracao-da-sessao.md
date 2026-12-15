# [HU-027-aviso-de-expiracao-da-sessao]

> Backlog: [HU-027-aviso-de-expiracao-da-sessao](../backlog.md) · Requer: [HU-002-cadastro-e-acesso-do-paciente](HU-002-cadastro-e-acesso-do-paciente.md), [HU-003-cadastro-e-acesso-do-profissional](HU-003-cadastro-e-acesso-do-profissional.md)

## História
Como paciente ou profissional de saúde, quero ser avisado com o tempo restante antes de minha sessão expirar por inatividade e poder continuar conectado, para não perder o que estou fazendo e ter meus dados protegidos quando me ausento.

## Critérios de aceitação
- [ ] **Dado** que estou conectado e sem atividade há 28 minutos, **quando** faltam 2 minutos para a sessão expirar, **então** vejo um aviso com a contagem regressiva do tempo restante e as opções de continuar conectado ou sair.
- [ ] **Dado** que o aviso está aberto, **quando** escolho continuar conectado, **então** a sessão é renovada, o aviso fecha e continuo na mesma tela sem perder o que digitei.
- [ ] **Dado** que o aviso está aberto, **quando** escolho sair, **então** a sessão é encerrada na hora.
- [ ] **Dado** que não respondi ao aviso, **quando** a contagem chega a zero, **então** a sessão é encerrada e sou levado à tela de entrada com a mensagem de que saí por inatividade.
- [ ] **Dado** que estou usando a plataforma — navegando, clicando ou digitando —, **quando** a atividade acontece, **então** a contagem de inatividade recomeça e o aviso não aparece.
- [ ] **Dado** que fiquei mais de 30 minutos sem atividade com a página fechada ou o computador suspenso, **quando** volto à plataforma, **então** preciso entrar de novo.

## Plano de execução
- **Dependências:** HU-002 e HU-003 (acesso do paciente e do profissional) entregues.
- **Backend:** limite de 30 minutos de inatividade aplicado também na renovação da sessão, para que a sessão ociosa não possa ser retomada mesmo com a página fechada; renovação explícita a partir do aviso.
- **Frontend:** contagem de inatividade a partir da atividade do usuário; aviso com contagem regressiva aos 2 minutos finais, com continuar e sair; encerramento e mensagem na tela de entrada.
- **Testes:** aviso aos 28 minutos; continuar renova sem perder conteúdo; sair encerra; expiração sem resposta; atividade reinicia a contagem; retorno após inatividade com a página fechada exige nova entrada.
- **Docs:** fluxo de renovação e encerramento de sessão atualizado com a expiração por inatividade.

## Fora de escopo
- Limite de inatividade configurável pelo usuário.
- Preservação do conteúdo não salvo depois que a sessão expira (o rascunho do registro de atendimento é tratado na HU-030).
- Sessão do administrador.

## Sugestões
- Com a plataforma aberta em mais de uma aba, a atividade em uma deveria contar para todas, e o aviso não deveria aparecer numa aba enquanto o usuário trabalha em outra.
- Depois de entrar de novo, voltar à página em que o usuário estava reduz a frustração da expiração.
- Avaliar se a área do administrador deve seguir a mesma regra, provavelmente com um limite menor.
- O aviso precisa ser anunciado por leitores de tela e operável pelo teclado, porque interrompe o que o usuário está fazendo.
