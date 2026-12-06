import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useSessionStore } from '@/shared/stores/session'
import { router } from '@/app/router/index'
import { authReturnPath, clearWalletInvitation, walletInvitation } from './walletInvitation'

vi.mock('@/features/auth/pages/AuthView.vue', () => ({ default: {} }))
vi.mock('@/features/auth/pages/OnboardingView.vue', () => ({ default: {} }))
vi.mock('../pages/WalletInvitationView.vue', () => ({ default: {} }))

beforeEach(() => { setActivePinia(createPinia()); useSessionStore().hydrate(null) })

afterEach(() => {
  useSessionStore().publish(null)
  const token = walletInvitation()
  if (token) clearWalletInvitation(token)
})

describe('wallet invitation navigation', () => {
  it('keeps the invitation through sign-in and onboarding without carrying the token in their URLs', async () => {
    await router.replace('/zaproszenie#token=test-invitation')
    expect(router.currentRoute.value.path).toBe('/auth')
    expect(router.currentRoute.value.query.redirect).toBe('/wallet-invitation')
    expect(router.currentRoute.value.fullPath).not.toContain('test-invitation')
    expect(walletInvitation()).toBe('test-invitation')

    const user = { id: '1', email: 'invitee@example.test', isAdmin: false, onboardingCompleted: false }
    const session = useSessionStore()
    session.publish(user)
    await router.push(authReturnPath(router.currentRoute.value.query.redirect))
    expect(router.currentRoute.value.path).toBe('/onboarding')
    expect(router.currentRoute.value.query.redirect).toBe('/wallet-invitation')

    session.updateUser({ ...user, onboardingCompleted: true })
    await router.push(authReturnPath(router.currentRoute.value.query.redirect))
    expect(router.currentRoute.value.fullPath).toBe('/wallet-invitation')
    expect(walletInvitation()).toBe('test-invitation')
  })
})
