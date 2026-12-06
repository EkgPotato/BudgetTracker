import type { RouteRecordRaw } from 'vue-router'

export const walletRoutes: RouteRecordRaw[] = [
  {
    path: '/wallet-invitation',
    name: 'wallet-invitation',
    component: () => import('./pages/WalletInvitationView.vue'),
    meta: { titleKey: 'sharing.invitationTitle' },
  },
  {
    path: '/invitations',
    name: 'received-invitations',
    component: () => import('./pages/ReceivedInvitationsView.vue'),
    meta: { titleKey: 'sharing.receivedInvitations', beforeOnboarding: true },
  },
]
