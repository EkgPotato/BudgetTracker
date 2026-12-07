<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { ApiError, api, apiErrorMessage } from '@/shared/api/client'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import RowActions from '@/shared/ui/RowActions.vue'
import { t } from '@/shared/i18n/index'
import { formatMoney } from '@/shared/lib/money'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import { appEvents } from '@/shared/lib/appEvents'
import { accountTypeLabel, type Account, type AccountType } from '@/shared/api/types'
import AccountTransfer from '../components/AccountTransfer.vue'

const accounts = ref<Account[]>([])
const error = ref('')
const saved = ref('')
const loading = ref(true)
const busy = ref(false)
const editingAccount = ref<Account | null>(null)
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()
const budgetSpace = useBudgetSpace()
const { activeId, isOwner } = storeToRefs(budgetSpace)
const { refresh } = budgetSpace
const form = ref<{ name: string; description: string; type: AccountType; openingBalance: number }>({ name: '', description: '', type: 'bank', openingBalance: 0 })
const activeAccounts = computed(() => accounts.value.filter(account => account.budgetSpaceId === activeId.value && account.isActive !== false))

async function load(): Promise<void> {
  loading.value = true; error.value = ''
  try { accounts.value = activeId.value ? await api.accounts(activeId.value) : [] }
  catch (caughtError: unknown) { error.value = apiErrorMessage(caughtError, t('finance.accounts.loadError')) }
  finally { loading.value = false }
}

function showWriteError(caught: unknown): void {
  error.value = apiErrorMessage(caught, t('finance.accounts.createError'))
  if (caught instanceof ApiError && caught.status === 404) void refresh().catch(() => undefined)
}

async function save(): Promise<void> {
  if (busy.value || !isOwner.value) return
  error.value = ''; saved.value = ''
  if (!activeId.value) { error.value = t('finance.accounts.selectBudgetSpace'); return }
  if (!editingAccount.value && !Number.isFinite(form.value.openingBalance)) { error.value = t('finance.accounts.invalidOpeningBalance'); return }
  busy.value = true
  try {
    if (editingAccount.value) {
      await api.updateAccount(editingAccount.value.id, { budgetSpaceId: activeId.value, name: form.value.name, description: form.value.description, type: form.value.type })
      saved.value = t('finance.accounts.updated')
    } else {
      await api.createAccount({ ...form.value, budgetSpaceId: activeId.value })
      saved.value = t('finance.accounts.created')
    }
    form.value = { name: '', description: '', type: 'bank', openingBalance: 0 }
    editingAccount.value = null
    await load()
    window.dispatchEvent(new Event(appEvents.accountsChanged))
  } catch (caughtError: unknown) { showWriteError(caughtError) }
  finally { busy.value = false }
}

function archive(account: Account): void {
  requestConfirmation({
    title: t('finance.accounts.archiveTitle'),
    description: t('finance.accounts.archiveConfirm'),
    subject: account.name,
    confirmLabel: t('finance.accounts.archive'),
    async run() {
      if (!isOwner.value) return
      busy.value = true
      error.value = ''
      try { await api.archiveAccount(account.id); await load(); window.dispatchEvent(new Event(appEvents.accountsChanged)) }
      catch (caught: unknown) { showWriteError(caught) }
      finally { busy.value = false }
    },
  })
}

function openEdit(account: Account): void {
  editingAccount.value = account
  form.value = { name: account.name, description: account.description ?? '', type: account.type, openingBalance: 0 }
  error.value = ''
}

function cancelEdit(): void {
  editingAccount.value = null
  form.value = { name: '', description: '', type: 'bank', openingBalance: 0 }
  error.value = ''
}

onMounted(() => { void load() })
</script>

<template>
  <div class="accounts-page"><div class="grid two wide-first">
    <section class="panel" aria-live="polite">
      <div class="panel-title"><h2>{{ t('finance.accounts.activeAccounts') }}</h2><span>{{ t('finance.accounts.count', { count: activeAccounts.length }) }}</span></div>
      <p v-if="loading" class="muted">{{ t('finance.accounts.loading') }}</p>
      <template v-else>
        <div v-for="account in activeAccounts" :key="account.id" class="account-row">
          <span class="account-icon">▣</span>
          <span>{{ account.name }}<small>{{ accountTypeLabel(account.type) }}<template v-if="account.description"> · {{ account.description }}</template></small></span>
          <strong>{{ formatMoney(account.balance) }}</strong>
          <RowActions
            v-if="isOwner"
            :row-name="account.name"
            :disabled="busy"
            :actions="[
              { label: t('finance.accounts.edit'), run: () => openEdit(account) },
              { label: t('finance.accounts.archive'), run: () => archive(account), danger: true },
            ]"
          />
        </div>
        <p v-if="!activeAccounts.length && !error" class="empty">{{ t('finance.accounts.empty') }}</p>
        <div v-if="error" class="notice" role="alert">{{ error }} <el-button @click="load">{{ t('operations.retry') }}</el-button></div>
      </template>
    </section>

    <section v-if="isOwner" class="panel"><h2>{{ editingAccount ? t('finance.accounts.editTitle') : t('finance.accounts.newAccount') }}</h2><form novalidate @submit.prevent="save">
      <label>{{ t('finance.accounts.name') }}<el-input v-model.trim="form.name" required :placeholder="t('finance.accounts.namePlaceholder')" /></label>
      <label>{{ t('finance.accounts.description') }}<el-input v-model.trim="form.description" :placeholder="t('finance.accounts.descriptionPlaceholder')" /></label>
      <label>{{ t('finance.accounts.type') }}<el-select v-model="form.type"><el-option value="bank" :label="t('finance.accountTypes.bank')" /><el-option value="savings" :label="t('finance.accountTypes.savings')" /></el-select></label>
      <label v-if="!editingAccount">{{ t('finance.accounts.openingBalance') }}<el-input v-model.number="form.openingBalance" type="number" step="0.01" /></label>
      <p v-if="error" class="notice">{{ error }}</p><p v-if="saved" class="success">{{ saved }}</p>
      <div class="account-form-actions"><el-button v-if="editingAccount" :disabled="busy" @click="cancelEdit">{{ t('finance.transactions.cancel') }}</el-button><el-button type="primary" native-type="submit" :disabled="busy || loading">{{ busy ? t('finance.accounts.saving') : (editingAccount ? t('finance.accounts.save') : t('finance.accounts.add')) }}</el-button></div>
    </form></section>
    <p v-else class="muted">{{ t('sharing.ownerOnlyAccounts') }}</p>
  </div><AccountTransfer :key="activeId" :budget-space-id="activeId" @transferred="load" /></div>
  <ActionConfirmationDialog
    v-if="isOwner && confirmation"
    v-model="confirmationOpen"
    :action="confirmation"
    @confirm="confirmAction"
  />
</template>

<style scoped>.accounts-page{display:grid;gap:24px}.account-row{grid-template-columns:auto minmax(0,1fr) auto auto}.account-form-actions{display:flex;justify-content:flex-end;gap:8px}</style>