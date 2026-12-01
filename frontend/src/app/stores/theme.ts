import { defineStore } from 'pinia'
import { ref } from 'vue'
import { storageKeys } from '@/shared/lib/browserStorage'

export type Theme = 'light' | 'dark'

function initialTheme(): Theme {
  const stored = localStorage.getItem(storageKeys.theme)
  if (stored === 'dark' || stored === 'light') return stored
  return window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'
}

export const useThemeStore = defineStore('theme', () => {
  const theme = ref<Theme>(initialTheme())

  function applyTheme(): void {
    document.documentElement.classList.toggle('dark', theme.value === 'dark')
  }

  function setTheme(value: Theme): void {
    theme.value = value
    localStorage.setItem(storageKeys.theme, value)
    applyTheme()
  }

  return { theme, applyTheme, setTheme }
})
