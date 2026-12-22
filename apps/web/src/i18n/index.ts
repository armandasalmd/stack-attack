import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import en from './locales/en.json'

// Importing this file once (main.tsx, and test-setup.ts for tests) sets up i18n for the whole app.
// The strings are bundled, so init finishes synchronously and no component ever has to wait for it.
// Outside React (e.g. the socket client) use `i18n.t(...)`; in components use `useTranslation()`.
void i18n.use(initReactI18next).init({
  lng: 'en',
  fallbackLng: 'en',
  resources: { en: { translation: en } },
  interpolation: { escapeValue: false }, // React already escapes
})

export default i18n
