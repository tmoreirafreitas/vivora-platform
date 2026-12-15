# [HU-028-dispositivos-conectados]

> Backlog: [HU-028-dispositivos-conectados](../backlog.md) · Requer: [HU-002-cadastro-e-acesso-do-paciente](HU-002-cadastro-e-acesso-do-paciente.md), [HU-003-cadastro-e-acesso-do-profissional](HU-003-cadastro-e-acesso-do-profissional.md)

## História
Como paciente ou profissional de saúde, quero ver os dispositivos conectados à minha conta e encerrar os que não reconheço, para manter o controle do meu acesso.

## Critérios de aceitação
- [ ] **Dado** que estou conectado, **quando** abro dispositivos conectados, **então** vejo cada sessão ativa com navegador, sistema operacional, início da sessão e último acesso, do acesso mais recente para o mais antigo, com o dispositivo atual identificado como "este dispositivo".
- [ ] **Dado** que vejo um dispositivo que não reconheço, **quando** o encerro, **então** ele sai da lista e, na próxima ação naquele dispositivo, é preciso entrar de novo.
- [ ] **Dado** que tenho outros dispositivos conectados, **quando** escolho encerrar todos os outros, **então** só o dispositivo atual continua conectado.
- [ ] **Dado** que uma sessão expirou ou foi encerrada, **quando** abro a lista, **então** ela não aparece.
- [ ] **Dado** que tento encerrar uma sessão que não é minha, **quando** confirmo, **então** a ação é negada sem revelar que a sessão existe.

## Plano de execução
- **Dependências:** HU-002 e HU-003 (acesso do paciente e do profissional) entregues.
- **Dados:** por sessão, navegador e sistema operacional identificados na entrada e instante do último acesso.
- **Backend:** listagem das sessões ativas do próprio usuário; encerramento de uma sessão e de todas as outras, invalidando a renovação delas.
- **Frontend:** tela de dispositivos conectados em minha conta, para paciente e profissional, com encerrar um e encerrar todos os outros, ambos com confirmação.
- **Testes:** listagem e ordem; identificação do dispositivo atual; encerramento de um e de todos os outros; sessão encerrada perde o acesso; sessões expiradas fora da lista; sessão alheia negada.
- **Docs:** fluxo de renovação e encerramento de sessão atualizado.

## Fora de escopo
- Localização aproximada do dispositivo.
- Aviso por e-mail de entrada em dispositivo novo.
- Nome personalizado para dispositivos.
- Troca de senha a partir da lista.

## Sugestões
- O acesso já obtido por um dispositivo encerrado continua válido por poucos minutos, até vencer. Vale deixar isso claro na tela ("o encerramento vale em alguns minutos") ou decidir se o encerramento deve ser imediato.
- Sessões abertas antes desta entrega não têm navegador e sistema registrados; podem aparecer como "dispositivo não identificado".
- O aviso de entrada em dispositivo novo é um complemento natural de segurança para uma próxima história.
