import type { RouteRecordRaw } from 'vue-router'

export const accountsRoutes: RouteRecordRaw[] = [
  {
    path: '/accounts',
    name: 'accounts',
    component: () => import('./pages/AccountsView.vue'),
    meta: { titleKey: 'nav.accounts', wallet: true },
  },
]
