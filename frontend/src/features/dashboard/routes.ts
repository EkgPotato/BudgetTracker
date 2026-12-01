import type { RouteRecordRaw } from 'vue-router'

export const dashboardRoutes: RouteRecordRaw[] = [
  {
    path: '/',
    name: 'dashboard',
    component: () => import('./pages/DashboardView.vue'),
    meta: { titleKey: 'nav.overview', wallet: true },
  },
]
