import type { RouteRecordRaw } from 'vue-router'

export const categoriesRoutes: RouteRecordRaw[] = [
  {
    path: '/kategorie',
    name: 'categories',
    component: () => import('./pages/CategoriesView.vue'),
    meta: { titleKey: 'nav.categories', wallet: true },
  },
]
