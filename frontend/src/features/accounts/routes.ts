import type { RouteRecordRaw } from 'vue-router'

export const accountsRoutes: RouteRecordRaw[] = [
  { path: '/transfery', redirect: { name: 'accounts' } },
  {
    path: '/konta',
    name: 'accounts',
    component: () => import('./pages/AccountsView.vue'),
    meta: { titleKey: 'nav.accounts', wallet: true },
  },
]
