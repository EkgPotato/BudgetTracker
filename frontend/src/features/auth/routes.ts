import type { RouteRecordRaw } from 'vue-router'

export const authRoutes: RouteRecordRaw[] = [
  {
    path: '/auth',
    name: 'auth',
    component: () => import('./pages/AuthView.vue'),
    meta: { public: true, titleKey: 'route.auth' },
  },
  {
    path: '/onboarding',
    name: 'onboarding',
    component: () => import('./pages/OnboardingView.vue'),
    meta: { public: true, onboarding: true, titleKey: 'route.onboarding' },
  },
]
