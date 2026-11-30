import { afterEach, describe, expect, it, vi } from 'vitest'
import { session } from './api'
import { router } from './router'
import { authReturnPath, clearWalletInvitation, walletInvitation } from './walletInvitation'

vi.mock('./views/AuthView.vue', () => ({ default: {} }))
vi.mock('./views/OnboardingView.vue', () => ({ default: {} }))
vi.mock('./views/WalletInvitationView.vue', () => ({ default: {} }))

afterEach(() => {
  session.clear()
  const token = walletInvitation()
  if (token) clearWalletInvitation(token)
})

describe('wallet invitation navigation', () => {
  it('keeps the invitation through sign-in and onboarding without carrying the token in their URLs', async () => {
    await router.replace('/zaproszenie#token=test-invitation')
    expect(router.currentRoute.value.path).toBe('/auth')
    expect(router.currentRoute.value.query.redirect).toBe('/zaproszenie')
    expect(router.currentRoute.value.fullPath).not.toContain('test-invitation')
    expect(walletInvitation()).toBe('test-invitation')

    const user = { id: '1', email: 'invitee@example.test', isAdmin: false, onboardingCompleted: false }
    session.save({ user, accessToken: 'test-auth-token' })
    await router.push(authReturnPath(router.currentRoute.value.query.redirect))
    expect(router.currentRoute.value.path).toBe('/onboarding')
    expect(router.currentRoute.value.query.redirect).toBe('/zaproszenie')

    session.updateUser({ ...user, onboardingCompleted: true })
    await router.push(authReturnPath(router.currentRoute.value.query.redirect))
    expect(router.currentRoute.value.fullPath).toBe('/zaproszenie')
    expect(walletInvitation()).toBe('test-invitation')
  })
})
