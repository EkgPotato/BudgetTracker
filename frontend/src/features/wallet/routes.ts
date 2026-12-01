import type { RouteRecordRaw } from 'vue-router'

export const walletRoutes: RouteRecordRaw[] = [
  {
    path: '/zaproszenie',
    name: 'wallet-invitation',
    component: () => import('./pages/WalletInvitationView.vue'),
    meta: { titleKey: 'sharing.invitationTitle' },
  },
]
