import { ref } from 'vue'
import { storageKeys } from '@/shared/lib/browserStorage'

const invitationPath = '/wallet-invitation'
const invitationKey = storageKeys.pendingInvitation
const pendingToken = ref(localStorage.getItem(invitationKey))

export function rememberWalletInvitation(token: string): void {
  localStorage.setItem(invitationKey, token)
  pendingToken.value = token
}

export function walletInvitation(): string | null {
  return pendingToken.value
}

export function clearWalletInvitation(token: string): void {
  if (localStorage.getItem(invitationKey) === token) localStorage.removeItem(invitationKey)
  pendingToken.value = localStorage.getItem(invitationKey)
}

export function syncWalletInvitation(event: StorageEvent): void {
  if (event.key === invitationKey || event.key === null) pendingToken.value = localStorage.getItem(invitationKey)
}

export function safeReturnPath(value: unknown): string {
  if (typeof value !== 'string' || !value.startsWith('/') || value.startsWith('//') || value.includes('\\')) return '/'
  const path = value.split(/[?#]/, 1)[0]
  return path === '/auth' || path === '/onboarding' ? '/' : value
}

export function authReturnPath(redirect: unknown): string {
  return localStorage.getItem(invitationKey) ? invitationPath : safeReturnPath(redirect)
}
