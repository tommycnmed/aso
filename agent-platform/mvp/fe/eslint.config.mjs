import nx from '@nx/eslint-plugin';

export default [
  ...nx.configs['flat/base'],
  ...nx.configs['flat/typescript'],
  ...nx.configs['flat/javascript'],
  {
    ignores: ['**/dist'],
  },
  {
    files: ['**/*.ts', '**/*.tsx', '**/*.js', '**/*.jsx'],
    rules: {
      '@nx/enforce-module-boundaries': [
        'error',
        {
          enforceBuildableLibDependency: true,
          allow: ['^.*/eslint(\\.base)?\\.config\\.[cm]?[jt]s$'],
          depConstraints: [
            {
              sourceTag: 'scope:fe-core',
              onlyDependOnLibsWithTags: [
                'scope:fe-core',
                'type:models',
                'type:utils',
              ],
            },
            {
              sourceTag: 'scope:fe-shared',
              onlyDependOnLibsWithTags: [
                'scope:fe-core',
                'scope:fe-shared',
                'type:models',
                'type:utils',
              ],
            },
            {
              sourceTag: 'scope:fe-domain-*',
              onlyDependOnLibsWithTags: [
                'scope:fe-core',
                'scope:fe-shared',
                'type:models',
                'type:utils',
              ],
            },
            {
              sourceTag: 'scope:fe-app-*',
              onlyDependOnLibsWithTags: [
                'scope:fe-core',
                'scope:fe-shared',
                'scope:fe-domain-*',
                'type:models',
                'type:utils',
              ],
            },
            {
              sourceTag: '*',
              onlyDependOnLibsWithTags: ['*'],
            },
          ],
        },
      ],
    },
  },
  {
    files: [
      '**/*.ts',
      '**/*.tsx',
      '**/*.cts',
      '**/*.mts',
      '**/*.js',
      '**/*.jsx',
      '**/*.cjs',
      '**/*.mjs',
    ],
    rules: {},
  },
  {
    files: ['**/*.html'],
    rules: {
      '@angular-eslint/template/label-has-associated-control': 'off',
      '@angular-eslint/template/click-events-have-key-events': 'off',
      '@angular-eslint/template/interactive-supports-focus': 'off',
    },
  },
];
