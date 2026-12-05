/**
 * Theme ported from the BlockLedger prototype (src/presentation/Web/src/styles.css):
 * sage-green brand, green-tinted neutrals, DM Sans body + Manrope display type.
 * `slate` is remapped to the prototype's neutrals so every existing slate-* class picks up the theme.
 * @type {import('tailwindcss').Config}
 */
export default {
  content: ['./index.html', './src/**/*.{ts,tsx}'],
  theme: {
    extend: {
      colors: {
        brand: {
          50: '#f5f8f5', 100: '#edf4ee', 200: '#e0ebe2', 300: '#c4d6c8', 400: '#92ae98',
          500: '#78a07f', 600: '#587d65', 700: '#456b55', 800: '#365b45', 900: '#23332b',
        },
        slate: {
          50: '#f5f7f4',   // canvas
          100: '#edf0ed',
          200: '#e9eeea',  // card borders
          300: '#dfe6e0',  // input borders
          400: '#9aa59f',
          500: '#89958e',
          600: '#65746b',
          700: '#4b5c53',
          800: '#34443b',
          900: '#1d2925',  // ink
        },
        mint: { bg: '#edf5ee', fg: '#64856d' },
        lavender: { bg: '#f2eef8', fg: '#82749b' },
        peach: { bg: '#fbf0e9', fg: '#ba8064', dot: '#d78c66' },
      },
      fontFamily: {
        sans: ['"DM Sans"', 'ui-sans-serif', 'system-ui', '-apple-system', 'Segoe UI', 'sans-serif'],
        display: ['Manrope', '"DM Sans"', 'ui-sans-serif', 'system-ui', 'sans-serif'],
      },
      boxShadow: {
        button: '0 2px 5px #456b5522',
        modal: '0 22px 70px #18281f2b',
      },
    },
  },
  plugins: [],
};
