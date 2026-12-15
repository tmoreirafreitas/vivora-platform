import tseslint from 'typescript-eslint';
import { testNaming } from './tools/eslint/test-naming.rule.mjs';

export default tseslint.config(
  {
    ignores: ['dist/**', 'node_modules/**', '.angular/**', 'tools/**'],
  },
  ...tseslint.configs.recommended,
  {
    files: ['src/**/*.ts'],
    plugins: {
      vivora: {
        rules: {
          'test-naming': testNaming,
        },
      },
    },
    rules: {
      // Premissa VIII — nomenclatura automatizada no linter (verificação [B]).
      'vivora/test-naming': 'error',
    },
  },
);
