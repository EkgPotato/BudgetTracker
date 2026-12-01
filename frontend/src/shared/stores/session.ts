import { defineStore } from 'pinia'
import { computed, shallowRef } from 'vue'
import { storageKeys } from '@/shared/lib/browserStorage'

export interface AuthUser {
  id: string
  email: string
  isAdmin: boolean
  displayName?: string
  onboardingCompleted?: boolean
}

export interface AuthResult {
  accessToken: string
  user: AuthUser
}

function isAuthUser(value: unknown): value is AuthUser {
  if (typeof value !== 'object' || value === null) return false
  const candidate = value as Record<string, unknown>
  return typeof candidate.id === 'string' && typeof candidate.email === 'string' && typeof candidate.isAdmin === 'boolean'
}

function readStoredSession(): AuthResult | null {
  const stored = localStorage.getItem(storageKeys.session)
  if (stored === null) return null
  try {
    const result = JSON.parse(stored) as Partial<AuthResult> | null
    if (result && typeof result.accessToken === 'string' && result.accessToken && isAuthUser(result.user)) {
      return { accessToken: result.accessToken, user: result.user }
    }
  } catch { /* Discard malformed browser data. */ }
  localStorage.removeItem(storageKeys.session)
  return null
}

export const useSessionStore = defineStore('session', () => {
  const current = shallowRef(readStoredSession())
  const user = computed(() => current.value?.user ?? null)

  // Compare against storage even if a cross-tab event has not arrived yet.
  function getToken(): string | null {
    return readStoredSession()?.accessToken ?? null
  }

  function save(result: AuthResult): void {
    localStorage.setItem(storageKeys.session, JSON.stringify(result))
    current.value = result
  }

  function updateUser(user: AuthUser): void {
    const stored = readStoredSession()
    if (stored) save({ ...stored, user })
  }

  function clear(): void {
    localStorage.removeItem(storageKeys.session)
    current.value = null
  }

  function syncStorage(event: StorageEvent): void {
    if (event.key === storageKeys.session || event.key === null) current.value = readStoredSession()
  }

  return { current, user, getToken, save, updateUser, clear, syncStorage }
})
