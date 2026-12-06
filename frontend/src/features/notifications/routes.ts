import type { RouteRecordRaw } from 'vue-router'
import '@/shared/i18n/locales/notifications'

export const notificationRoutes: RouteRecordRaw[] = [{
  path: '/notifications',
  component: () => import('./pages/NotificationsView.vue'),
  meta: { titleKey: 'nav.notifications' },
}]
