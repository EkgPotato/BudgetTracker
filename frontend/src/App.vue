<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ChevronDown, ChevronLeft, CreditCard, FolderTree, House, LogOut, Plus, ReceiptText, WalletCards } from '@lucide/vue'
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
const walletPicker = ref(false)
const walletName = ref('')
const walletBusy = ref(false)
const walletError = ref('')
const { spaces, activeId, active, setSpaces, select } = useBudgetSpace()
const canSwitchWallet = computed(() => spaces.value.length > 1)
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
          <button class="wallet-trigger" :class="{ selectable: canSwitchWallet }" type="button" :aria-expanded="canSwitchWallet ? walletPicker : undefined" @click="canSwitchWallet && (walletPicker=!walletPicker)"><WalletCards :size="17" /><span><strong>{{ active.name }}</strong></span><ChevronDown v-if="canSwitchWallet" :size="16" :class="{ rotated: walletPicker }" /></button>
          <el-tooltip :content="t('finance.wallet.add')" placement="right"><button class="wallet-add" type="button" :aria-label="t('finance.wallet.add')" @click="walletDialog=true"><Plus :size="17" /></button></el-tooltip>
        </div>
        <div v-if="walletPicker && canSwitchWallet" class="wallet-list"><button v-for="space in spaces" :key="space.id" type="button" :class="{ active: space.id === activeId }" @click="select(space.id); walletPicker=false"><span>{{ space.name }}</span><span v-if="space.id === activeId">✓</span></button></div>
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
  <el-dialog v-model="walletDialog" class="wallet-dialog" width="min(430px, 92vw)" destroy-on-close @closed="walletName=''; walletError=''">
    <template #header><div class="wallet-dialog-heading"><span><WalletCards :size="21" /></span><div><h2>{{ t('finance.wallet.title') }}</h2><p>{{ t('finance.wallet.description') }}</p></div></div></template>
    <form class="wallet-form" @submit.prevent="createWallet"><label>{{ t('finance.wallet.name') }}<el-input v-model.trim="walletName" autofocus required :placeholder="t('finance.wallet.placeholder')" /></label><p v-if="walletError" class="notice" role="alert">{{ walletError }}</p><div><el-button @click="walletDialog=false">{{ t('finance.transactions.cancel') }}</el-button><el-button type="primary" native-type="submit" :loading="walletBusy">{{ t('finance.wallet.create') }}</el-button></div></form>
  </el-dialog>
  </el-config-provider>
</template>
<style scoped>
.sidebar{z-index:5;transition:width .25s ease,padding .25s ease}.app-shell main{transition:margin-left .25s ease}.sidebar-toggle{position:absolute;top:31px;right:-14px;display:grid;place-items:center;width:28px;height:28px;padding:0;border:1px solid #8296b5;border-radius:50%;background:#244a87;color:#fff;box-shadow:0 2px 8px #071a3e40;cursor:pointer;z-index:1;transition:background-color .2s ease,box-shadow .2s ease}.sidebar-toggle:hover{background:#3664aa;box-shadow:0 3px 12px #071a3e66}.sidebar-toggle:focus-visible{outline:3px solid #ffc941;outline-offset:3px}.sidebar-toggle svg{transition:transform .25s ease}.sidebar-collapsed .sidebar-toggle svg{transform:rotate(180deg)}.avatar{text-decoration:none}.sidebar-wallet{position:relative;margin:-8px 1px 20px;padding:4px 2px}.sidebar-wallet-controls{display:flex;gap:7px;align-items:stretch}.wallet-trigger{display:flex;flex:1;min-width:0;align-items:center;gap:9px;padding:11px;border:1px solid #365886;border-radius:12px;background:linear-gradient(135deg,#203d6c,#19345e);color:#fff;text-align:left}.wallet-trigger.selectable{cursor:pointer;transition:border-color .18s ease,background .18s ease}.wallet-trigger.selectable:hover{border-color:#6184b6;background:#244573}.wallet-trigger>span{display:grid;min-width:0;flex:1}.wallet-trigger strong{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:13px}.wallet-trigger svg{color:#bed1ef;flex:none}.wallet-trigger .rotated{transform:rotate(180deg)}.wallet-add{display:grid;place-items:center;width:39px;border:1px solid #4d6e9b;border-radius:12px;background:#254a7d;color:#e6efff;cursor:pointer;transition:transform .18s ease,background .18s ease}.wallet-add:hover{background:#32609e;transform:translateY(-1px)}.wallet-list{position:absolute;z-index:8;right:0;left:0;top:100%;display:grid;gap:3px;margin-top:7px;padding:6px;border:1px solid #3c5e8e;border-radius:12px;background:#17345f;box-shadow:0 14px 30px #07182f80}.wallet-list button{display:flex;justify-content:space-between;gap:10px;width:100%;padding:9px 10px;border:0;border-radius:8px;background:transparent;color:#cbd9f2;font:600 12px inherit;text-align:left;cursor:pointer}.wallet-list button:hover,.wallet-list button.active{background:#2c5795;color:#fff}.wallet-form{display:grid;gap:16px;margin:0}.wallet-form>div{display:flex;justify-content:flex-end;gap:8px}.wallet-dialog-heading{display:flex;align-items:flex-start;gap:12px}.wallet-dialog-heading>span{display:grid;place-items:center;width:40px;height:40px;border-radius:12px;background:#e4edff;color:#2854ae}.wallet-dialog-heading h2{margin:0;color:#172a4d;font-size:18px}.wallet-dialog-heading p{margin:3px 0 0;color:#71809e;font-size:12px}.wallet-dialog :deep(.el-dialog__header){margin-right:0;padding:18px 24px 2px}.wallet-dialog :deep(.el-dialog__body){padding:8px 24px 22px}.sidebar-collapsed .sidebar{width:68px;padding:19px 8px 14px}.sidebar-collapsed .brand{padding:2px 7px 31px}.brand-name,.nav-label,.main-nav a span,.account-details,.logout-button span,.sidebar-wallet{white-space:nowrap;overflow:hidden;transition:opacity .15s ease}.sidebar-collapsed .brand-name,.sidebar-collapsed .nav-label,.sidebar-collapsed .main-nav a span,.sidebar-collapsed .account-details,.sidebar-collapsed .logout-button span,.sidebar-collapsed .sidebar-wallet{opacity:0;visibility:hidden;width:0;height:0;margin:0;padding:0;border:0}.sidebar-collapsed .main-nav a{justify-content:center;padding:11px;gap:0}.sidebar-collapsed .main-nav a svg{flex-shrink:0}.sidebar-collapsed .sidebar-account{display:block;padding:15px 7px 0;text-align:center}.sidebar-collapsed .avatar{margin:auto}.sidebar-collapsed .logout-button{width:36px;min-height:36px;margin-top:12px;gap:0}.sidebar-collapsed main{margin-left:68px}@media(max-width:800px){.sidebar-toggle{display:none}}@media(prefers-reduced-motion:reduce){.sidebar,.app-shell main,.sidebar-toggle,.sidebar-toggle svg,.brand-name,.nav-label,.main-nav a span,.account-details,.logout-button span,.sidebar-wallet{transition:none}}
</style>
