import type { RouteRecordRaw } from 'vue-router'

export const transactionsRoutes: RouteRecordRaw[] = [
  {
    path: '/transactions',
    name: 'transactions',
    component: () => import('./pages/TransactionsView.vue'),
    meta: { titleKey: 'nav.transactions', wallet: true },
  },
]
