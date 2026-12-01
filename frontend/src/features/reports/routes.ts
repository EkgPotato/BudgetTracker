import type { RouteRecordRaw } from 'vue-router'

export const reportsRoutes: RouteRecordRaw[] = [
  {
    path: '/raporty',
    name: 'reports',
    component: () => import('./pages/ReportsView.vue'),
    meta: { titleKey: 'nav.reports', wallet: true },
  },
]
