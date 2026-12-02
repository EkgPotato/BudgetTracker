import { createRouter, createWebHistory } from 'vue-router'
import { accountsRoutes } from '@/features/accounts/routes'
import { authRoutes } from '@/features/auth/routes'
import { readEmailConfirmation } from '@/features/auth/lib/emailConfirmation'
import { categoriesRoutes } from '@/features/categories/routes'
import { dashboardRoutes } from '@/features/dashboard/routes'
import { profileRoutes } from '@/features/profile/routes'
import { reportsRoutes } from '@/features/reports/routes'
import { transactionsRoutes } from '@/features/transactions/routes'
import { walletRoutes } from '@/features/wallet/routes'
import { onSessionExpired } from '@/shared/api/client'
import { useSessionStore } from '@/shared/stores/session'
import { authReturnPath, rememberWalletInvitation } from '@/features/wallet/lib/walletInvitation'

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    ...authRoutes,
    ...walletRoutes,
    ...dashboardRoutes,
    ...transactionsRoutes,
    ...accountsRoutes,
    ...categoriesRoutes,
    ...reportsRoutes,
    ...profileRoutes,
  ]
})
onSessionExpired(() => {
  const current = router.currentRoute.value
  if (current.path !== '/auth') {
    void router.replace({ path: '/auth', query: { reason: 'expired', redirect: current.fullPath } })
  }
})
router.beforeEach((to) => {
  if (to.path === '/auth' && (readEmailConfirmation(to) || to.query.confirmation === 'done')) return true
  if (to.path === '/zaproszenie' && to.hash) {
    const token = new URLSearchParams(to.hash.slice(1)).get('token')
    if (token && token.length <= 512) rememberWalletInvitation(token)
    return { path: to.path, replace: true }
  }
  const session = useSessionStore()
  const token = session.getToken()
  if (!to.meta.public && !token) return { path: '/auth', query: { redirect: to.fullPath } }
  if (to.meta.onboarding && !token) return '/auth'
  if (token && !session.user?.onboardingCompleted && !to.meta.onboarding) return { path: '/onboarding', query: { redirect: to.fullPath } }
  if (to.path === '/auth' && token) return session.user?.onboardingCompleted ? authReturnPath(to.query.redirect) : '/onboarding'
})
