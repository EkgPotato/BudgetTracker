<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ChevronLeft, CreditCard, FolderTree, House, LogOut, Plus, ReceiptText, WalletCards, X } from '@lucide/vue'
import { useRoute, useRouter } from 'vue-router'
import { api, apiErrorMessage, session } from '@/api'
import LanguageSelector from '@/components/LanguageSelector.vue'
import ThemeToggle from '@/components/ThemeToggle.vue'
import { locale, t } from '@/i18n'
import en from 'element-plus/es/locale/lang/en'
import pl from 'element-plus/es/locale/lang/pl'
import { useBudgetSpace } from '@/budgetSpace'

const route = useRoute()
const router = useRouter()
const title = computed(() => t(String(route.meta.titleKey ?? 'nav.overview')))
const isPublic = computed(() => Boolean(route.meta.public))
const user = computed(() => session.user)
const collapsed = ref(localStorage.getItem('grosik.sidebar-collapsed') === 'true')
const walletDialog = ref(false)
const walletName = ref('')
const walletBusy = ref(false)
const walletError = ref('')
const { spaces, activeId, active, setSpaces, select } = useBudgetSpace()
function toggleSidebar(): void {
  collapsed.value = !collapsed.value
  localStorage.setItem('grosik.sidebar-collapsed', String(collapsed.value))
}
const links = [
  { to: '/', labelKey: 'nav.overview', icon: House },
  { to: '/transakcje', labelKey: 'nav.transactions', icon: ReceiptText },
  { to: '/konta', labelKey: 'nav.accounts', icon: CreditCard },
  { to: '/kategorie', labelKey: 'nav.categories', icon: FolderTree },
]

function logout(): void { session.clear(); router.push('/auth') }

async function loadSpaces(): Promise<void> { setSpaces(await api.spaces()) }
async function createWallet(): Promise<void> {
  if (!walletName.value.trim() || walletBusy.value) return
  walletBusy.value = true; walletError.value = ''
  try { const space = await api.createSpace(walletName.value.trim()); await loadSpaces(); select(space.id); walletName.value = ''; walletDialog.value = false }
  catch (caught: unknown) { walletError.value = apiErrorMessage(caught, t('auth.operationFailed')) }
  finally { walletBusy.value = false }
}

onMounted(async () => {
  const token = session.token
  if (!token) return

  try {
    const user = await api.me()
    if (session.token === token) session.updateUser(user)
  } catch { /* Keep the current session if the server cannot be reached. */ }
  try { await loadSpaces() } catch { /* Views display their own loading errors. */ }
})

watch(() => route.fullPath, () => {
  if (session.token && !spaces.value.length) void loadSpaces().catch(() => undefined)
})
</script>

<template>
  <el-config-provider :locale="locale === 'pl' ? pl : en">
  <RouterView v-if="isPublic" />
  <div v-else class="app-shell" :class="{ 'sidebar-collapsed': collapsed }">
    <aside id="main-sidebar" class="sidebar">
      <RouterLink class="brand" to="/" :aria-label="t('app.brandHome')">
        <span class="brand-mark">G</span><span class="brand-name">Grosik</span>
      </RouterLink>
      <button class="sidebar-toggle" type="button" :aria-label="t(collapsed ? 'nav.expand' : 'nav.collapse')" :title="t(collapsed ? 'nav.expand' : 'nav.collapse')" aria-controls="main-sidebar" :aria-expanded="!collapsed" @click="toggleSidebar"><ChevronLeft :size="16" aria-hidden="true" /></button>
      <section v-if="active" class="sidebar-wallet" :aria-label="t('finance.accounts.budgetSpace')">
        <div class="sidebar-wallet-controls">
          <el-select class="wallet-select" :model-value="activeId" :aria-label="t('finance.accounts.budgetSpace')" @update:model-value="select">
            <template #prefix><WalletCards :size="17" /></template>
            <el-option v-for="space in spaces" :key="space.id" :label="space.name" :value="space.id" />
          </el-select>
          <el-tooltip :content="t('finance.wallet.add')" placement="right"><button class="wallet-add" type="button" :aria-label="t('finance.wallet.add')" @click="walletDialog=true"><Plus :size="17" /></button></el-tooltip>
        </div>
      </section>
      <p class="nav-label">{{ t('nav.finance') }}</p>
      <nav class="main-nav" :aria-label="t('app.mainNavigation')">
        <RouterLink v-for="link in links" :key="link.to" :to="link.to" :aria-label="t(link.labelKey)">
          <component :is="link.icon" :size="18" :stroke-width="2" aria-hidden="true" /><span>{{ t(link.labelKey) }}</span>
        </RouterLink>
      </nav>
      <div class="sidebar-account">
        <RouterLink class="avatar" to="/profil" :aria-label="t('app.openProfile')">{{ user?.email?.slice(0, 2).toUpperCase() || 'G' }}</RouterLink>
        <RouterLink class="account-details" to="/profil" :aria-label="t('app.openProfile')"><strong>{{ user?.displayName || user?.email || t('app.defaultUser') }}</strong><small>{{ user?.email || 'Grosik' }}</small></RouterLink>
        <button class="logout-button" type="button" :aria-label="t('app.logout')" @click="logout"><LogOut :size="15" /><span>{{ t('app.logout') }}</span></button>
      </div>
    </aside>
    <main>
      <header class="app-header">
        <h1>{{ title }}</h1>
        <div class="header-actions"><ThemeToggle /><LanguageSelector /><RouterLink class="button primary add-transaction-button" :to="{ path: '/transakcje', query: { add: '1' } }"><Plus :size="17" /><span>{{ t('app.addExpense') }}</span></RouterLink></div>
      </header>
      <RouterView />
    </main>
  </div>
  <el-dialog v-model="walletDialog" class="wallet-dialog" header-class="wallet-dialog-empty-header" body-class="wallet-dialog-body" width="min(430px, calc(100vw - 32px))" :show-close="false" align-center destroy-on-close @closed="walletName=''; walletError=''">
    <div class="wallet-modal">
      <div class="wallet-dialog-heading"><span><WalletCards :size="20" /></span><div><h2>{{ t('finance.wallet.title') }}</h2><p>{{ t('finance.wallet.description') }}</p></div><button class="wallet-dialog-close" type="button" :aria-label="t('finance.transactions.cancel')" @click="walletDialog=false"><X :size="18" /></button></div>
      <form class="wallet-form" @submit.prevent="createWallet"><label>{{ t('finance.wallet.name') }}<el-input v-model.trim="walletName" autofocus required :placeholder="t('finance.wallet.placeholder')" /></label><p v-if="walletError" class="notice" role="alert">{{ walletError }}</p><div class="wallet-dialog-actions"><el-button @click="walletDialog=false">{{ t('finance.transactions.cancel') }}</el-button><el-button type="primary" native-type="submit" :loading="walletBusy">{{ t('finance.wallet.create') }}</el-button></div></form>
    </div>
  </el-dialog>
  </el-config-provider>
</template>
<style scoped>
.sidebar{z-index:5;transition:width .25s ease,padding .25s ease}.app-shell main{transition:margin-left .25s ease}.sidebar-toggle{position:absolute;top:31px;right:-14px;display:grid;place-items:center;width:28px;height:28px;padding:0;border:1px solid #8296b5;border-radius:50%;background:#244a87;color:#fff;box-shadow:0 2px 8px #071a3e40;cursor:pointer;z-index:1;transition:background-color .2s ease,box-shadow .2s ease}.sidebar-toggle:hover{background:#3664aa;box-shadow:0 3px 12px #071a3e66}.sidebar-toggle:focus-visible{outline:3px solid #ffc941;outline-offset:3px}.sidebar-toggle svg{transition:transform .25s ease}.sidebar-collapsed .sidebar-toggle svg{transform:rotate(180deg)}.avatar{text-decoration:none}.sidebar-wallet{margin:-8px 1px 20px;padding:4px 2px}.sidebar-wallet-controls{display:flex;align-items:center;gap:8px}.wallet-select{flex:1;min-width:0}.wallet-select :deep(.el-select__wrapper){min-height:42px;border:1px solid #365886;border-radius:11px;background:linear-gradient(135deg,#203d6c,#19345e);box-shadow:none!important}.wallet-select :deep(.el-select__selected-item),.wallet-select :deep(.el-select__caret){color:#fff}.wallet-select :deep(.el-select__prefix){color:#bed1ef}.wallet-select :deep(.el-select__wrapper:hover),.wallet-select :deep(.el-select__wrapper.is-focused){border-color:#7699cb;background:#244573;box-shadow:0 0 0 3px #89aef329!important}.wallet-add{display:grid;flex:0 0 38px;place-items:center;width:38px;height:38px;padding:0;border:1px solid #4d6e9b;border-radius:10px;background:#254a7d;color:#e6efff;cursor:pointer;transition:transform .18s ease,background .18s ease,border-color .18s ease}.wallet-add:hover{border-color:#7597c7;background:#32609e;transform:translateY(-1px)}.wallet-add:focus-visible{outline:2px solid #a9c2e8;outline-offset:2px}.wallet-modal{display:grid}.wallet-dialog-heading{display:flex;align-items:flex-start;gap:11px;padding:20px 20px 16px}.wallet-dialog-heading>span{display:grid;flex:0 0 36px;place-items:center;width:36px;height:36px;border-radius:10px;background:#e4edff;color:#2854ae}.wallet-dialog-heading h2{margin:0;color:#172a4d;font-size:18px}.wallet-dialog-heading p{max-width:280px;margin:3px 0 0;color:#71809e;font-size:12px;line-height:1.45}.wallet-dialog-close{display:grid;flex:0 0 32px;place-items:center;width:32px;height:32px;margin:-4px -4px 0 auto;padding:0;border:0;border-radius:8px;background:transparent;color:#7a879e;cursor:pointer}.wallet-dialog-close:hover{background:#f0f3f8;color:#273b5c}.wallet-form{display:grid;gap:16px;margin:0;padding:0 20px 20px}.wallet-dialog-actions{display:flex;justify-content:flex-end;gap:8px;margin:2px 0 0;padding:0;background:transparent}:deep(.wallet-dialog){margin:0;border-radius:16px;overflow:hidden;box-shadow:0 20px 50px #172a4d2e}:deep(.wallet-dialog .el-input__wrapper){min-height:44px;border-radius:10px;box-shadow:0 0 0 1px #d8e1ef inset}:deep(.wallet-dialog .el-input__wrapper.is-focus){box-shadow:0 0 0 1px #4d75e6 inset,0 0 0 4px #4d75e621}:deep(.wallet-dialog .el-button){min-height:38px;border-radius:9px;font-weight:700}.sidebar-collapsed .sidebar{width:68px;padding:19px 8px 14px}.sidebar-collapsed .brand{padding:2px 7px 31px}.brand-name,.nav-label,.main-nav a span,.account-details,.logout-button span,.sidebar-wallet{white-space:nowrap;overflow:hidden;transition:opacity .15s ease}.sidebar-collapsed .brand-name,.sidebar-collapsed .nav-label,.sidebar-collapsed .main-nav a span,.sidebar-collapsed .account-details,.sidebar-collapsed .logout-button span,.sidebar-collapsed .sidebar-wallet{opacity:0;visibility:hidden;width:0;height:0;margin:0;padding:0;border:0}.sidebar-collapsed .main-nav a{justify-content:center;padding:11px;gap:0}.sidebar-collapsed .main-nav a svg{flex-shrink:0}.sidebar-collapsed .sidebar-account{display:block;padding:15px 7px 0;text-align:center}.sidebar-collapsed .avatar{margin:auto}.sidebar-collapsed .logout-button{width:36px;min-height:36px;margin-top:12px;gap:0}.sidebar-collapsed main{margin-left:68px}@media(max-width:800px){.sidebar-toggle{display:none}}@media(prefers-reduced-motion:reduce){.sidebar,.app-shell main,.sidebar-toggle,.sidebar-toggle svg,.brand-name,.nav-label,.main-nav a span,.account-details,.logout-button span,.sidebar-wallet{transition:none}}
</style>
<style>
.wallet-dialog-empty-header { display: none !important; }
.wallet-dialog-body { padding: 0 !important; }
</style>
