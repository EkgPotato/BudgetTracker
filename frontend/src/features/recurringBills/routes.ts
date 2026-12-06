import type { RouteRecordRaw } from 'vue-router'

export const recurringBillsRoutes: RouteRecordRaw[] = [
  {
    path: '/recurring-bills',
    name: 'recurring-bills',
    component: () => import('./pages/RecurringBillsView.vue'),
    meta: { titleKey: 'route.recurringBills', wallet: true },
  },
]
