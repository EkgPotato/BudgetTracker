import type { RouteRecordRaw } from 'vue-router'

export const categoriesRoutes: RouteRecordRaw[] = [
  {
    path: '/categories',
    name: 'categories',
    component: () => import('./pages/CategoriesView.vue'),
    meta: { titleKey: 'nav.categories', wallet: true },
  },
]
