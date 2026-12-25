module.exports = {
  content: [
    './apps/**/*.{html,ts}',
    './libs/**/*.{html,ts}',
  ],
  darkMode: 'class',
  corePlugins: {
    preflight: false,
  },
  theme: {
    extend: {
      colors: {
        primary: {
          DEFAULT: '#4f46e5',
          hover: '#4338ca',
          light: '#eef2ff',
          dark: '#3730a3',
        },
        surface: {
          light: '#ffffff',
          dark: '#0f172a',
        },
        border: {
          light: '#e2e8f0',
          dark: '#334155',
        },
        ink: {
          light: '#0f172a',
          muted: '#64748b',
          dark: '#f8fafc',
          'dark-muted': '#94a3b8',
        },
      },
      borderRadius: {
        card: '0.75rem',
      },
      boxShadow: {
        card: '0 1px 3px 0 rgb(15 23 42 / 0.06), 0 1px 2px -1px rgb(15 23 42 / 0.06)',
      },
    },
  },
  plugins: [],
};
