import { defineStore } from 'pinia'
import { ref, shallowRef } from 'vue'
import { storageKeys } from '@/shared/lib/browserStorage'

export interface AuthUser {
  id: string
  email: string
  isAdmin: boolean
  displayName?: string
  onboardingCompleted?: boolean
}

export const useSessionStore = defineStore('session', () => {
  const user = shallowRef<AuthUser | null>(null)
  const initialized = ref(false)
  let hydratedRevision = revision()

  // Remove the previous release's browser-stored credentials on upgrade.
  localStorage.removeItem(storageKeys.session)

  function revision(): string | null {
    return localStorage.getItem(storageKeys.sessionRevision)
  }

  function hydrate(value: AuthUser | null): void {
    hydratedRevision = revision()
    user.value = value
    initialized.value = true
  }

  function publish(value: AuthUser | null): void {
    localStorage.setItem(storageKeys.sessionRevision, crypto.getRandomValues(new Uint32Array(4)).join('-'))
    hydrate(value)
  }

  function updateUser(value: AuthUser): void {
    if (user.value?.id === value.id) user.value = value
  }

  function isCurrent(): boolean { return hydratedRevision === revision() }

  return { user, initialized, revision, isCurrent, hydrate, publish, updateUser }
})
