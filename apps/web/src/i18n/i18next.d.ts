import 'i18next'
import type en from './locales/en.json'

// Types the keys of `t()` from en.json, so a missing or misspelt key is a compile error.
declare module 'i18next' {
  interface CustomTypeOptions {
    resources: { translation: typeof en }
    strictKeyChecks: true
  }
}
