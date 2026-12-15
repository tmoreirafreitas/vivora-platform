// Regra ESLint local — Premissa VIII da constituição (VIVORA).
// Nomes de teste de frontend seguem `Deve_[Comportamento]_[Condicao]`,
// PascalCase com underscores (a sintaxe JS permite o underscore inicial e
// interno; espaços não são permitidos em string, mas a asserção é textual).

const PADRAO_NOME_DE_TESTE = /^Deve(?:_[A-Za-zÀ-ÿ0-9]+)+$/;

function extraiNomeDoCallee(callee) {
  if (callee.type === 'Identifier') {
    return callee.name;
  }
  // it.each(...) / test.only(...) ainda são it/test
  if (
    callee.type === 'MemberExpression' &&
    callee.object.type === 'Identifier'
  ) {
    return callee.object.name;
  }
  return null;
}

export const testNaming = {
  meta: {
    type: 'problem',
    schema: [],
    messages: {
      nomenclaturaInvalida:
        'Nome de teste "{{nome}}" viola a Premissa VIII: use Deve_[Comportamento]_[Condicao] (PascalCase com underscores, em português).',
    },
  },
  create(context) {
    return {
      CallExpression(node) {
        const nomeDoFn = extraiNomeDoCallee(node.callee);
        if (nomeDoFn !== 'it' && nomeDoFn !== 'test') {
          return;
        }

        const primeiroArgumento = node.arguments[0];
        if (
          !primeiroArgumento ||
          primeiroArgumento.type !== 'Literal' ||
          typeof primeiroArgumento.value !== 'string'
        ) {
          context.report({
            node,
            messageId: 'nomenclaturaInvalida',
            data: { nome: '<nome dinâmico>' },
          });
          return;
        }

        if (!PADRAO_NOME_DE_TESTE.test(primeiroArgumento.value)) {
          context.report({
            node,
            messageId: 'nomenclaturaInvalida',
            data: { nome: primeiroArgumento.value },
          });
        }
      },
    };
  },
};
