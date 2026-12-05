import type { RouteRecordRaw } from 'vue-router'

export const recurringBillsRoutes: RouteRecordRaw[] = [
  {
    path: '/rachunki-cykliczne',
    name: 'recurring-bills',
    component: () => import('./pages/RecurringBillsView.vue'),
    meta: { titleKey: 'route.recurringBills', wallet: true },
  },
]
