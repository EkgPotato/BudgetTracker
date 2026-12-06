<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { storeToRefs } from 'pinia'
import { Bell, CalendarClock, ChevronLeft, CreditCard, FolderTree, House, LogOut, Mail, Plus, ReceiptText, Users, WalletCards } from '@lucide/vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError, api, apiErrorMessage, onWalletAccessLost, restoreSession } from '@/shared/api/client'
import { brandAssets, productName } from '@/shared/config/product'
import { storageKeys } from '@/shared/lib/browserStorage'
import { useSessionStore } from '@/shared/stores/session'
import AppDialog from '@/shared/ui/AppDialog.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import ThemeToggle from '@/app/components/ThemeToggle.vue'
import WalletSharingDialog from '@/features/wallet/components/WalletSharingDialog.vue'
import { locale, t } from '@/shared/i18n/index'
import en from 'element-plus/es/locale/lang/en'
import pl from 'element-plus/es/locale/lang/pl'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import { syncWalletInvitation } from '@/features/wallet/lib/walletInvitation'
import '@/shared/i18n/locales/walletPlanning'

const route = useRoute()
const router = useRouter()
const title = computed(() => t(String(route.meta.titleKey ?? 'nav.overview')))
const isPublic = computed(() => Boolean(route.meta.public))
const session = useSessionStore()
const { user } = storeToRefs(session)
const collapsed = ref(localStorage.getItem(storageKeys.sidebarCollapsed) === 'true')
const walletDialog = ref(false)
const sharingDialog = ref(false)
const walletName = ref('')
const walletBusy = ref(false)
const walletError = ref('')
const spacesError = ref('')
const logoutBusy = ref(false)
const logoutError = ref('')
const budgetSpace = useBudgetSpace()
const { spaces, activeId, active, loaded } = storeToRefs(budgetSpace)
const { select, refresh, remember, forget, reset } = budgetSpace
const walletPage = computed(() => Boolean(route.meta.wallet))
function toggleSidebar(): void {
  collapsed.value = !collapsed.value
  localStorage.setItem(storageKeys.sidebarCollapsed, String(collapsed.value))
}
const links = [
  { to: '/', labelKey: 'nav.overview', icon: House },
  { to: '/transactions', labelKey: 'nav.transactions', icon: ReceiptText },
  { to: '/accounts', labelKey: 'nav.accounts', icon: CreditCard },
  { to: '/categories', labelKey: 'nav.categories', icon: FolderTree },
  { to: '/recurring-bills', labelKey: 'nav.recurringBills', icon: CalendarClock },
  { to: '/notifications', labelKey: 'nav.notifications', icon: Bell },
  { to: '/invitations', labelKey: 'sharing.receivedInvitations', icon: Mail },
]

async function logout(): Promise<void> {
  if (logoutBusy.value) return
  logoutBusy.value = true
  logoutError.value = ''
  try {
    await api.logout()
    session.publish(null)
    await router.push('/auth')
  } catch (error: unknown) {
    if (!(error instanceof ApiError && error.status === 401))
      logoutError.value = apiErrorMessage(error, t('auth.logoutFailed'))
  } finally { logoutBusy.value = false }
}

async function loadSpaces(): Promise<void> {
  if (!session.user) return
  try { await refresh(); spacesError.value = '' }
  catch (caught: unknown) { spacesError.value = apiErrorMessage(caught, t('sharing.walletLoadFailed')) }
}
function walletLabel(name: string, isShared: boolean): string {
  return isShared ? t('sharing.markedWallet', { wallet: name }) : name
}
async function createWallet(): Promise<void> {
  if (!walletName.value.trim() || walletBusy.value) return
  const revision = session.revision()
  walletBusy.value = true; walletError.value = ''
  try {
    const space = await api.createSpace(walletName.value.trim())
    if (session.revision() !== revision) return
    remember(space)
    walletName.value = ''
    walletDialog.value = false
  }
  catch (caught: unknown) { walletError.value = apiErrorMessage(caught, t('auth.operationFailed')) }
  finally { walletBusy.value = false }
}

const removeWalletAccessListener = onWalletAccessLost(id => {
  forget(id)
  void loadSpaces()
})

async function refreshOnFocus(): Promise<void> {
  await restoreSession(true)
  if (!isPublic.value) void loadSpaces()
}
async function syncStorage(event: StorageEvent): Promise<void> {
  if (event.storageArea !== localStorage) return
  syncWalletInvitation(event)
  if (event.key !== storageKeys.sessionRevision && event.key !== null) return
  await restoreSession(true)
  if (!session.user && !isPublic.value) void router.replace('/auth')
}

onMounted(async () => {
  window.addEventListener('focus', refreshOnFocus)
  window.addEventListener('storage', syncStorage)
  void loadSpaces()
})

onBeforeUnmount(() => {
  removeWalletAccessListener()
  window.removeEventListener('focus', refreshOnFocus)
  window.removeEventListener('storage', syncStorage)
})
watch(() => route.path, () => { if (!isPublic.value) void loadSpaces() })
watch(() => user.value?.id, (id, previous) => {
  if (!previous || id === previous) return
  reset()
  walletDialog.value = false
  sharingDialog.value = false
  if (id && !isPublic.value) void loadSpaces()
})
watch(activeId, () => { sharingDialog.value = false })
</script>

<template>
  <el-config-provider :locale="locale === 'pl' ? pl : en">
  <RouterView v-if="isPublic" />
  <div v-else class="app-shell" :class="{ 'sidebar-collapsed': collapsed }">
    <aside id="main-sidebar" class="sidebar">
      <RouterLink class="brand" to="/" :aria-label="t('app.brandHome')">
        <img class="brand-lockup" :src="brandAssets.darkLogo" alt="" width="266" height="80" />
        <img class="brand-mark" :src="brandAssets.darkIcon" alt="" width="100" height="100" />
      </RouterLink>
      <button class="sidebar-toggle" type="button" :aria-label="t(collapsed ? 'nav.expand' : 'nav.collapse')" :title="t(collapsed ? 'nav.expand' : 'nav.collapse')" aria-controls="main-sidebar" :aria-expanded="!collapsed" @click="toggleSidebar"><ChevronLeft :size="16" aria-hidden="true" /></button>
      <section class="sidebar-wallet" :aria-label="t('finance.accounts.budgetSpace')">
        <div class="sidebar-wallet-controls">
          <el-select v-if="active" class="wallet-select" :model-value="activeId" :aria-label="t('finance.accounts.budgetSpace')" @update:model-value="select">
            <template #prefix><WalletCards :size="17" /></template>
            <el-option v-for="space in spaces" :key="space.id" :label="walletLabel(space.name, space.isShared)" :value="space.id" />
          </el-select>
          <button class="wallet-add" type="button" :aria-label="t('finance.wallet.add')" :title="t('finance.wallet.add')" @click="walletDialog = true"><Plus :size="17" /></button>
        </div>
        <button v-if="active" class="sidebar-sharing" type="button" @click="sharingDialog = true"><Users :size="15" aria-hidden="true" />{{ t('sharing.title') }}</button>
      </section>
      <p class="nav-label">{{ t('nav.finance') }}</p>
      <nav class="main-nav" :aria-label="t('app.mainNavigation')">
        <RouterLink v-for="link in links" :key="link.to" :to="link.to" :aria-label="t(link.labelKey)" :title="t(link.labelKey)">
          <component :is="link.icon" :size="18" :stroke-width="2" aria-hidden="true" /><span>{{ t(link.labelKey) }}</span>
        </RouterLink>
      </nav>
      <div class="sidebar-account">
        <RouterLink class="avatar" to="/profile" :aria-label="t('app.openProfile')">{{ user?.email?.slice(0, 2).toUpperCase() || productName[0] }}</RouterLink>
        <RouterLink class="account-details" to="/profile" :aria-label="t('app.openProfile')"><strong>{{ user?.displayName || user?.email || t('app.defaultUser') }}</strong><small>{{ user?.email || productName }}</small></RouterLink>
        <button class="logout-button" type="button" :aria-label="t('app.logout')" :disabled="logoutBusy" @click="logout"><LogOut :size="15" /><span>{{ t('app.logout') }}</span></button>
      </div>
    </aside>
    <main>
      <p v-if="logoutError" class="notice" role="alert">{{ logoutError }}</p>
      <header class="app-header">
        <h1>{{ title }}</h1>
        <div class="header-actions"><ThemeToggle /><LanguageSelector /><RouterLink v-if="active" class="button primary add-transaction-button" :to="{ path: '/transactions', query: { add: '1' } }"><Plus :size="17" /><span>{{ t('app.addExpense') }}</span></RouterLink></div>
      </header>
      <div class="compact-wallet" :aria-label="t('finance.accounts.budgetSpace')">
        <el-select v-if="active" class="compact-wallet-select" :model-value="activeId" :aria-label="t('finance.accounts.budgetSpace')" @update:model-value="select">
          <el-option v-for="space in spaces" :key="space.id" :label="walletLabel(space.name, space.isShared)" :value="space.id" />
        </el-select>
        <el-button :aria-label="t('finance.wallet.add')" :title="t('finance.wallet.add')" @click="walletDialog = true"><Plus :size="17" aria-hidden="true" /></el-button>
        <el-button v-if="active" :aria-label="t('sharing.title')" :title="t('sharing.title')" @click="sharingDialog = true"><Users :size="17" aria-hidden="true" /></el-button>
      </div>
      <template v-if="walletPage && !active">
        <p v-if="spacesError" class="notice" role="alert">{{ spacesError }} <el-button @click="loadSpaces">{{ t('operations.retry') }}</el-button></p>
        <p v-else-if="!loaded" class="muted" role="status">{{ t('sharing.loading') }}</p>
        <div v-else class="panel"><p>{{ t('sharing.noWallets') }}</p><el-button type="primary" @click="walletDialog = true">{{ t('finance.wallet.add') }}</el-button></div>
      </template>
      <RouterView v-else v-slot="{ Component }">
        <component :is="Component" :key="walletPage ? activeId : route.path" />
      </RouterView>
    </main>
  </div>
  <WalletSharingDialog v-if="active && !isPublic" :key="activeId" v-model="sharingDialog" :wallet="active" />
  <AppDialog
    v-model="walletDialog"
    :title="t('finance.wallet.title')"
    :description="t('finance.wallet.description')"
    :icon="WalletCards"
    :busy="walletBusy"
    width="min(430px, 92vw)"
    @closed="walletName = ''; walletError = ''"
  >
    <form class="app-dialog-form" @submit.prevent="createWallet">
      <label>
        {{ t('finance.wallet.name') }}
        <el-input v-model.trim="walletName" autofocus required :placeholder="t('finance.wallet.placeholder')" />
      </label>
      <p v-if="walletError" class="notice" role="alert">{{ walletError }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="walletBusy" @click="walletDialog = false">{{ t('finance.transactions.cancel') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="walletBusy">{{ t('finance.wallet.create') }}</el-button>
      </div>
    </form>
  </AppDialog>
  </el-config-provider>
</template>
<style scoped>
.sidebar-sharing {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-top: 8px;
  padding: 5px 2px;
  border: 0;
  background: transparent;
  color: var(--color-sidebar-muted);
  font: inherit;
  font-size: 12px;
  cursor: pointer;
}

.sidebar-sharing:hover {
  color: var(--color-sidebar-text);
}

.sidebar-sharing:focus-visible {
  outline: 2px solid var(--color-sidebar-accent);
  outline-offset: 2px;
}

.compact-wallet {
  display: none;
}

.sidebar-collapsed .compact-wallet {
  display: flex;
}

.compact-wallet-select {
  flex: 1;
  max-width: 260px;
  min-width: 0;
}

.compact-wallet {
  align-items: center;
  gap: 8px;
  margin-bottom: 18px;
}

.compact-wallet .el-button+.el-button {
  margin-left: 0;
}

@media(max-width:800px) {
  .app-shell .compact-wallet {
    display: flex;
  }

  .app-shell .sidebar-wallet {
    display: none;
  }
}

.sidebar {
  z-index: 5;
  transition: width .25s ease,padding .25s ease;
}

.app-shell main {
  transition: margin-left .25s ease;
}

.sidebar-toggle {
  position: absolute;
  top: 31px;
  right: -14px;
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  padding: 0;
  border: 1px solid var(--color-sidebar-border);
  border-radius: 50%;
  background: var(--color-sidebar-raised);
  color: var(--color-sidebar-text);
  box-shadow: var(--shadow-button);
  cursor: pointer;
  z-index: 1;
  transition: background-color .2s ease,box-shadow .2s ease;
}

.sidebar-toggle:hover {
  background: var(--color-sidebar-hover);
}

.sidebar-toggle:focus-visible {
  outline: 3px solid var(--color-sidebar-accent);
  outline-offset: 3px;
}

.sidebar-toggle svg {
  transition: transform .25s ease;
}

.sidebar-collapsed .sidebar-toggle svg {
  transform: rotate(180deg);
}

.avatar {
  text-decoration: none;
}

.sidebar-wallet {
  margin: -8px 1px 20px;
  padding: 4px 2px;
}

.sidebar-wallet-controls {
  display: flex;
  align-items: center;
  gap: 8px;
}

.wallet-select {
  flex: 1;
  min-width: 0;
}

.wallet-select :deep(.el-select__wrapper) {
  min-height: 42px;
  border: 1px solid var(--color-sidebar-border);
  border-radius: 11px;
  background: var(--color-sidebar-raised);
  box-shadow: none!important;
}

.wallet-select :deep(.el-select__selected-item), .wallet-select :deep(.el-select__caret) {
  color: var(--color-sidebar-text);
}

.wallet-select :deep(.el-select__prefix) {
  color: var(--color-sidebar-muted);
}

.wallet-select :deep(.el-select__wrapper:hover), .wallet-select :deep(.el-select__wrapper.is-focused) {
  border-color: var(--color-sidebar-accent);
  background: var(--color-sidebar-hover);
  box-shadow: 0 0 0 2px var(--color-sidebar-accent)!important;
}

.wallet-add {
  display: grid;
  flex: 0 0 38px;
  place-items: center;
  width: 38px;
  height: 38px;
  padding: 0;
  border: 1px solid var(--color-sidebar-border);
  border-radius: 10px;
  background: var(--color-sidebar-raised);
  color: var(--color-sidebar-text);
  cursor: pointer;
  transition: transform .18s ease,background .18s ease,border-color .18s ease;
}

.wallet-add:hover {
  border-color: var(--color-sidebar-accent);
  background: var(--color-sidebar-hover);
  transform: translateY(-1px);
}

.wallet-add:focus-visible {
  outline: 2px solid var(--color-sidebar-accent);
  outline-offset: 2px;
}

.sidebar-collapsed .sidebar {
  width: 68px;
  padding: 19px 8px 14px;
}

.sidebar-collapsed .brand {
  padding: 2px 7px 31px;
}

.nav-label, .main-nav a span, .account-details, .logout-button span, .sidebar-wallet {
  white-space: nowrap;
  overflow: hidden;
  transition: opacity .15s ease;
}

.sidebar-collapsed .nav-label, .sidebar-collapsed .main-nav a span, .sidebar-collapsed .account-details, .sidebar-collapsed .logout-button span, .sidebar-collapsed .sidebar-wallet {
  opacity: 0;
  visibility: hidden;
  width: 0;
  height: 0;
  margin: 0;
  padding: 0;
  border: 0;
}

.sidebar-collapsed .main-nav a {
  justify-content: center;
  padding: 11px;
  gap: 0;
}

.sidebar-collapsed .main-nav a svg {
  flex-shrink: 0;
}

.sidebar-collapsed .sidebar-account {
  display: block;
  padding: 15px 7px 0;
  text-align: center;
}

.sidebar-collapsed .avatar {
  margin: auto;
}

.sidebar-collapsed .logout-button {
  width: 36px;
  min-height: 36px;
  margin-top: 12px;
  gap: 0;
}

.sidebar-collapsed main {
  margin-left: 68px;
}

@media(max-width:800px) {
  .sidebar-toggle {
    display: none;
  }
}

@media(prefers-reduced-motion:reduce) {
  .sidebar, .app-shell main, .sidebar-toggle, .sidebar-toggle svg, .nav-label, .main-nav a span, .account-details, .logout-button span, .sidebar-wallet {
    transition: none;
  }
}
</style>
