import { createPinia, setActivePinia } from 'pinia'
import { describe, expect, it, vi } from 'vitest'
import { router } from '@/app/router/index'
import { useSessionStore } from '@/shared/stores/session'
import { readEmailConfirmation } from './emailConfirmation'

vi.mock('@/features/auth/pages/AuthView.vue', () => ({ default: {} }))

describe('email confirmation links', () => {
  it('keeps the original signup link working', () => {
    expect(readEmailConfirmation({
      fullPath: '/auth?confirmUserId=user&confirmToken=token',
      query: { confirmUserId: 'user', confirmToken: 'token' },
    })).toEqual({ userId: 'user', token: 'token' })
  })

  it('decodes an email change link with a plus address from the raw fragment', () => {
    const route = router.resolve('/auth#confirmUserId=user&confirmToken=token&confirmEmail=new%2Bhome%40example.test')
    expect(readEmailConfirmation(route)).toEqual({ userId: 'user', token: 'token', newEmail: 'new+home@example.test' })
  })

  it('lets a signed-in user open their confirmation link before redirecting away from sign-in', async () => {
    setActivePinia(createPinia())
    const session = useSessionStore()
    session.save({ user: { id: 'user', email: 'current@example.test', isAdmin: false, onboardingCompleted: true },
      accessToken: 'test-auth-token' })

    try {
      await router.replace('/auth#confirmUserId=user&confirmToken=token&confirmEmail=new%40example.test')
      expect(router.currentRoute.value.path).toBe('/auth')
      expect(readEmailConfirmation(router.currentRoute.value)?.newEmail).toBe('new@example.test')
    } finally {
      session.clear()
      await router.replace('/auth')
    }
  })
})
