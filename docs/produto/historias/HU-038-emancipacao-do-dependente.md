# [HU-038-emancipacao-do-dependente]

> Backlog: [HU-038-emancipacao-do-dependente](../backlog.md) · Requer: [HU-037-dependentes](HU-037-dependentes.md)

## História
Como responsável por um dependente que completou 18 anos, quero transferir a ele uma conta própria com seu prontuário, para que ele passe a cuidar da própria saúde com privacidade.

## Critérios de aceitação
- [ ] **Dado** que meu dependente completou 18 anos, **quando** abro meus dependentes, **então** ele aparece como "maior de idade — aguardando transferência", não posso mais agendar em nome dele nem ver seu prontuário, e posso iniciar a transferência.
- [ ] **Dado** que meu dependente ainda não completou 18 anos, **quando** abro seus dados, **então** a transferência não está disponível.
- [ ] **Dado** que inicio a transferência, **quando** informo o e-mail do dependente, **então** ele recebe um convite para criar a própria conta; se o e-mail já pertence a outra conta, a transferência não é iniciada e sou orientado a procurar o suporte.
- [ ] **Dado** que o dependente recebeu o convite, **quando** o aceita e define sua senha, **então** passa a ter uma conta própria de paciente com seu prontuário, suas consultas passadas e futuras e seus dados, e deixa de constar entre os meus dependentes.
- [ ] **Dado** que a transferência foi concluída, **quando** há avisos e lembretes das consultas dele, **então** eles passam a chegar ao próprio jovem e não mais a mim.
- [ ] **Dado** que o convite venceu sem ser aceito, **quando** abro meus dependentes, **então** vejo que ele venceu e posso reenviá-lo.
- [ ] **Dado** que não sou o responsável pelo dependente, **quando** tento iniciar a transferência, **então** a ação é negada sem revelar que o dependente existe.

## Plano de execução
- **Dependência:** HU-037 (dependentes) entregue.
- **Dados:** convite de transferência com e-mail, validade e uso; a pessoa atendida passa de dependente a titular, preservando prontuário, consultas e vínculos de atendimento.
- **Backend:** suspensão do acesso do responsável a partir dos 18 anos, calculada pela data de nascimento; início da transferência pelo responsável; aceite do convite criando o acesso próprio e encerrando o vínculo de responsável; avisos redirecionados ao novo titular.
- **Frontend:** situação "aguardando transferência" e ação de transferir em meus dependentes; tela de aceite do convite com criação de senha; convite vencido com reenvio.
- **Testes:** acesso suspenso aos 18 anos; transferência indisponível antes; convite enviado e e-mail já em uso; aceite com prontuário e consultas preservados; avisos redirecionados; convite vencido e reenvio; ação negada a quem não é o responsável.
- **Docs:** fluxo da emancipação do dependente; regra de suspensão aos 18 anos.

## Fora de escopo
- Transferência iniciada pelo próprio jovem, sem o responsável.
- Junção com uma conta que o jovem já tenha criado.
- Manutenção de acesso do responsável depois dos 18 anos (adulto sob cuidado, HU-043).

## Sugestões
- Definir a validade do convite e quantas vezes ele pode ser reenviado.
- Se o responsável nunca transferir, o jovem fica sem acesso ao próprio prontuário. Vale prever um caminho pelo suporte e um lembrete ao responsável quando o dependente completar 18 anos.
- Consultas já marcadas para depois do aniversário continuam válidas; enquanto não houver transferência, definir se o responsável ainda pode cancelá-las.
- O jovem que já tem conta própria com o mesmo e-mail é um caso provável; o suporte precisará de um procedimento para unir as duas.
