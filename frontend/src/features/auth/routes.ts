import type { RouteRecordRaw } from 'vue-router'

export const authRoutes: RouteRecordRaw[] = [
  {
    path: '/auth',
    name: 'auth',
    component: () => import('./pages/AuthView.vue'),
    meta: { public: true, titleKey: 'route.auth' },
  },
  {
    path: '/reset-password',
    name: 'reset-password',
    component: () => import('./pages/PasswordResetView.vue'),
    meta: { public: true, titleKey: 'auth.resetPassword' },
  },
  {
    path: '/onboarding',
    name: 'onboarding',
    component: () => import('./pages/OnboardingView.vue'),
    meta: { public: true, onboarding: true, titleKey: 'route.onboarding' },
  },
]
