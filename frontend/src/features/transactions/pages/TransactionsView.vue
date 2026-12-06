<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { ReceiptText } from '@lucide/vue'
import { useRoute, useRouter } from 'vue-router'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import AppDialog from '@/shared/ui/AppDialog.vue'
import DescriptionTooltip from '@/shared/ui/DescriptionTooltip.vue'
import AccountTransfer from '@/features/accounts/components/AccountTransfer.vue'
import RowActions from '@/shared/ui/RowActions.vue'
import TransactionFilters from '../components/TransactionFilters.vue'
import { ApiError, api, apiErrorMessage, type TransactionSort, type TransferCopy } from '@/shared/api/client'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import { useTransactions } from '../composables/useTransactions'
import { localDateInputValue } from '@/shared/lib/date'
import { t } from '@/shared/i18n/index'
import { formatMoney } from '@/shared/lib/money'
import type { Transaction, TransactionKind } from '@/shared/api/types'
import { operationClass, operationLabel, operationSign } from '@/shared/lib/operations'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import '@/shared/i18n/locales/operationMessages'
import '@/shared/i18n/locales/walletPlanning'

const route = useRoute()
const router = useRouter()
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()
const isModalOpen = ref(false)
const busy = ref(false)
const error = ref('')
const saved = ref('')
const pageError = ref('')
const pageMessage = ref('')
const loading = ref(false)
const editing = ref<Transaction | null>(null)
const duplicating = ref(false)
const transferCopy = ref<TransferCopy | null>(null)
const transferOpen = ref(false)
const transferBusy = ref(false)
const loadingTransfer = ref(false)
const form = ref({ accountId: '', categoryId: '', kind: 'expense' as TransactionKind, amount: 0, occurredOn: localDateInputValue(), description: '' })

const {
  accounts,
  categories,
  filters,
  datePreset,
  sort,
  filteredItems,
  total,
  page,
  pageSize,
  load,
  loadPage: loadResults,
  applyPreset,
  resetFilters,
} = useTransactions()
const { activeId, isOwner } = storeToRefs(useBudgetSpace())

const activeAccounts = computed(() => accounts.value.filter(account => account.budgetSpaceId === activeId.value && account.isActive !== false))
const activeCategories = computed(() => categories.value.filter(category => category.budgetSpaceId === activeId.value && category.isActive !== false))
const availableCategories = computed(() => activeCategories.value.filter(category => category.appliesTo === form.value.kind))
function parentCategoryName(row: { categoryId?: string | null; parentCategoryName?: string }): string {
  if (row.parentCategoryName) return row.parentCategoryName
  const category = categories.value.find(item => item.id === row.categoryId)
  return category?.parentCategoryId ? categories.value.find(item => item.id === category.parentCategoryId)?.name ?? '' : ''
}
let initialized = false
let resultsVersion = 0

async function loadPage(): Promise<void> {
  await load()
  form.value.accountId ||= activeAccounts.value[0]?.id ?? ''
  form.value.categoryId ||= availableCategories.value[0]?.id ?? ''
}

async function refreshPage(): Promise<void> {
  loading.value = true
  pageError.value = ''
  try { await loadPage(); initialized = true } catch (caught: unknown) { pageError.value = apiErrorMessage(caught, t('finance.transactions.loadError')) }
  finally { loading.value = false }
}

async function refreshResults(): Promise<void> {
  const version = ++resultsVersion
  loading.value = true
  pageError.value = ''
  try { await loadResults() } catch (caught: unknown) { if (version === resultsVersion) pageError.value = apiErrorMessage(caught, t('finance.transactions.loadError')) }
  finally { if (version === resultsVersion) loading.value = false }
}

watch([filters, sort], () => {
  if (!initialized) return
  if (page.value !== 1) page.value = 1
  else void refreshResults()
}, { deep: true, flush: 'post' })
watch(page, () => { if (initialized) void refreshResults() })

const sortOrders: Array<TransactionSort['sortDirection'] | null> = ['descending', 'ascending', null]

function changeSort({ prop, order }: {
  prop: TransactionSort['sortBy']
  order: TransactionSort['sortDirection'] | null
}): void {
  sort.value = order ? { sortBy: prop, sortDirection: order } : null
}

function openModal(): void {
  error.value = ''
  saved.value = ''
  editing.value = null
  duplicating.value = false
  form.value = {
    accountId: activeAccounts.value[0]?.id ?? '',
    categoryId: activeCategories.value.find(category => category.appliesTo === 'expense')?.id ?? '',
    kind: 'expense', amount: 0, occurredOn: localDateInputValue(), description: '',
  }
  isModalOpen.value = true
}

function openEdit(row: Transaction): void {
  if (row.kind !== 'income' && row.kind !== 'expense') return
  editing.value = row
  duplicating.value = false
  error.value = ''; saved.value = ''
  form.value = { accountId: row.accountId, categoryId: row.categoryId ?? '', kind: row.kind, amount: row.amount, occurredOn: row.occurredOn, description: row.description ?? '' }
  isModalOpen.value = true
}

function duplicate(row: Transaction): void {
  if (row.kind !== 'income' && row.kind !== 'expense') return
  const accountId = activeAccounts.value.find(account => account.id === row.accountId)?.id ?? ''
  const categoryId = activeCategories.value.find(category => category.id === row.categoryId && category.appliesTo === row.kind)?.id ?? ''
  editing.value = null
  duplicating.value = true
  error.value = accountId && categoryId ? '' : t('transactionTools.chooseActiveDetails')
  saved.value = ''
  form.value = {
    accountId,
    categoryId,
    kind: row.kind,
    amount: row.amount,
    occurredOn: localDateInputValue(),
    description: row.description ?? '',
  }
  isModalOpen.value = true
}

async function duplicateTransfer(row: Transaction): Promise<void> {
  if (loadingTransfer.value) return
  const wallet = activeId.value
  loadingTransfer.value = true
  pageError.value = ''
  pageMessage.value = ''
  try {
    const copy = await api.transferCopy(row.id)
    if (wallet === activeId.value) {
      transferCopy.value = copy
      transferOpen.value = true
    }
  } catch (caught: unknown) {
    if (wallet === activeId.value) {
      await refreshResults()
      pageError.value = apiErrorMessage(caught, t('transactionTools.transferCopyError'))
    }
  } finally { loadingTransfer.value = false }
}

async function transferDuplicated(): Promise<void> {
  transferOpen.value = false
  await refreshPage()
  pageMessage.value = t('finance.transfer.created')
}

function closeModal(): void {
  if (!busy.value) isModalOpen.value = false
}

async function refreshAfterConflict(): Promise<void> {
  isModalOpen.value = false
  editing.value = null
  pageMessage.value = ''
  await refreshPage()
  pageError.value = t(pageError.value ? 'sharing.transactionConflictRefreshFailed' : 'sharing.transactionConflict')
}

async function save(): Promise<void> {
  if (busy.value) return
  error.value = ''
  saved.value = ''
  if (!form.value.accountId || !form.value.categoryId) { error.value = t('finance.transactions.missingAccountOrCategory'); return }
  if (!Number.isFinite(form.value.amount) || form.value.amount < 0.01) { error.value = t('finance.transactions.invalidAmount'); return }

  busy.value = true
  try {
    if (editing.value) await api.updateTransaction(editing.value.id, { ...form.value, version: editing.value.version })
    else await api.createTransaction(form.value)
  } catch (caughtError: unknown) {
    if (caughtError instanceof ApiError && editing.value && (caughtError.status === 409 || caughtError.status === 404))
      await refreshAfterConflict()
    else {
      error.value = apiErrorMessage(caughtError, t('finance.transactions.saveError'))
      if (caughtError instanceof ApiError && caughtError.status === 404) void refreshPage()
    }
    busy.value = false
    return
  }
  if (!editing.value) { form.value.amount = 0; form.value.description = '' }
  isModalOpen.value = false
  pageMessage.value = editing.value ? t('finance.transactions.updated') : t('finance.transactions.saved')
  editing.value = null
  await refreshPage()
  if (pageError.value) pageMessage.value = t('operations.refreshFailed')
  busy.value = false
}

function remove(row: Transaction): void {
  if (row.kind !== 'income' && row.kind !== 'expense') return
  requestConfirmation({
    title: t('finance.transactions.deleteTitle'),
    description: t('finance.transactions.deleteConfirm'),
    subject: row.description || operationLabel(row.kind),
    confirmLabel: t('finance.transactions.delete'),
    async run() {
      loading.value = true
      pageError.value = ''
      try { await api.deleteTransaction(row.id, row.version); pageMessage.value = t('finance.transactions.deleted'); await refreshPage() }
      catch (caught: unknown) {
        if (caught instanceof ApiError && (caught.status === 409 || caught.status === 404)) await refreshAfterConflict()
        else pageError.value = apiErrorMessage(caught, t('finance.transactions.saveError'))
      }
      finally { loading.value = false }
    },
  })
}

watch(() => route.query.add, value => {
  if (value === '1') { openModal(); void router.replace('/transactions') }
})

onMounted(() => {
  applyPreset()
  if (route.query.add === '1') { openModal(); void router.replace('/transactions') }
  void refreshPage()
})
</script>

<template>
  <div class="transactions-page">
    <section class="transaction-hero">
      <div><p class="section-kicker">{{ t('finance.transactions.kicker') }}</p><h2>{{ t('finance.transactions.title') }}</h2><p>{{ t('finance.transactions.subtitle') }}</p></div>
    </section>

    <p v-if="pageMessage" class="success" role="status">{{ pageMessage }}</p>
    <div v-if="pageError" class="notice" role="alert">{{ pageError }} <el-button @click="refreshPage">{{ t('operations.retry') }}</el-button></div>

    <TransactionFilters
      :accounts="activeAccounts"
      :categories="activeCategories"
      :filters="filters"
      :date-preset="datePreset"
      @clear="resetFilters"
      @update:date-preset="datePreset = $event"
      @preset-changed="applyPreset"
    />

    <section class="panel transaction-list">
      <div class="panel-head"><div><p class="section-kicker">{{ t('finance.transactions.historyKicker') }}</p><h3>{{ t('finance.transactions.listTitle') }}</h3></div><span class="count-badge">{{ t('finance.transactions.count', { count: total }) }}</span></div>
      <el-table v-loading="loading" :data="filteredItems" :empty-text="pageError ? t('finance.transactions.loadError') : t('finance.transactions.empty')" style="width:100%" @sort-change="changeSort">
        <el-table-column prop="kind" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.kind')" min-width="160">
          <template #default="{ row }">
            <span class="transaction-kind">{{ operationLabel(row.kind) }}<DescriptionTooltip :description="row.description" /></span>
          </template>
        </el-table-column>
        <el-table-column prop="category" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.category')" min-width="150"><template #default="{ row }">{{ parentCategoryName(row) || row.categoryName || t('finance.transactions.noCategory') }}</template></el-table-column>
        <el-table-column prop="subcategory" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.subcategory')" min-width="150"><template #default="{ row }">{{ parentCategoryName(row) ? row.categoryName : '—' }}</template></el-table-column>
        <el-table-column prop="account" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.account')" min-width="150"><template #default="{ row }">{{ row.accountName }}</template></el-table-column>
        <el-table-column prop="date" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.date')" min-width="120"><template #default="{ row }">{{ row.occurredOn }}</template></el-table-column>
        <el-table-column prop="amount" sortable="custom" :sort-orders="sortOrders" :label="t('finance.transactions.amount')" min-width="130" align="right"><template #default="{ row }"><strong :class="operationClass(row.kind)">{{ operationSign(row.kind) }}{{ formatMoney(row.amount) }}</strong></template></el-table-column>
        <el-table-column :label="t('finance.transactions.actions')" width="96" align="center" fixed="right">
          <template #default="{ row }">
            <RowActions
              v-if="row.kind === 'income' || row.kind === 'expense'"
              :row-name="row.description || operationLabel(row.kind)"
              :actions="[
                { label: t('finance.transactions.edit'), run: () => openEdit(row) },
                { label: t('transactionTools.duplicate'), run: () => duplicate(row) },
                { label: t('finance.transactions.delete'), run: () => remove(row), danger: true },
              ]"
            />
            <RowActions
              v-else-if="row.canDuplicateTransfer"
              :row-name="row.description || operationLabel(row.kind)"
              :actions="[{ label: t('transactionTools.duplicate'), run: () => duplicateTransfer(row) }]"
            />
            <span v-else class="muted">—</span>
          </template>
        </el-table-column>
      </el-table>
      <el-pagination v-if="total > pageSize" v-model:current-page="page" :page-size="pageSize" :total="total" layout="prev, pager, next" />
    </section>
  </div>

  <AppDialog
    v-model="isModalOpen"
    :title="t(editing ? 'finance.transactions.editTitle' : duplicating ? 'transactionTools.duplicateTitle' : 'finance.transactions.modalTitle')"
    :description="t(editing ? 'finance.transactions.editDescription' : duplicating ? 'transactionTools.duplicateDescription' : 'finance.transactions.modalDescription')"
    :icon="ReceiptText"
    :busy="busy"
  >
    <form class="app-dialog-form" novalidate @submit.prevent="save">
      <label>{{ t('finance.transactions.kind') }}<el-select v-model="form.kind" @change="form.categoryId = availableCategories[0]?.id || ''"><el-option value="expense" :label="t('finance.transactions.expense')" /><el-option value="income" :label="t('finance.transactions.income')" /></el-select></label>
      <div class="modal-two-columns"><label>{{ t('finance.transactions.account') }}<el-select v-model="form.accountId" filterable><el-option v-for="account in activeAccounts" :key="account.id" :value="account.id" :label="account.name" /></el-select></label><label>{{ t('finance.transactions.category') }}<el-select v-model="form.categoryId" filterable><el-option v-for="category in availableCategories" :key="category.id" :value="category.id" :label="`${category.parentCategoryId ? '↳ ' : ''}${category.name}`" /></el-select></label></div>
      <div class="modal-two-columns"><label>{{ t('finance.transactions.amount') }}<el-input v-model.number="form.amount" step="0.01" type="number" inputmode="decimal" required /></label><label>{{ t('finance.transactions.date') }}<el-date-picker v-model="form.occurredOn" type="date" value-format="YYYY-MM-DD" format="DD/MM/YYYY" :clearable="false" style="width:100%" /></label></div>
      <label>{{ t('finance.transactions.description') }}<el-input v-model.trim="form.description" :placeholder="t('finance.transactions.descriptionPlaceholder')" /></label>
      <div v-if="!loading && !pageError && !availableCategories.length" class="notice">
        {{ t(isOwner ? 'transactionTools.noCategoriesOwner' : 'transactionTools.noCategoriesEditor') }}
        <RouterLink v-if="isOwner && !busy" to="/categories" @click="closeModal">{{ t('transactionTools.manageCategories') }}</RouterLink>
      </div>
      <p v-if="error" class="notice" role="alert">{{ error }}</p>
      <p v-if="saved" class="success">{{ saved }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="busy" @click="closeModal">{{ t('finance.transactions.cancel') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="busy" :disabled="!availableCategories.length">{{ busy ? t('finance.transactions.saving') : (editing ? t('finance.transactions.update') : t('finance.transactions.save')) }}</el-button>
      </div>
    </form>
  </AppDialog>
  <AppDialog v-model="transferOpen" :title="t('transactionTools.duplicateTransfer')" :description="t('transactionTools.duplicateTransferDescription')" :icon="ReceiptText" :busy="transferBusy">
    <AccountTransfer
      v-if="transferOpen && transferCopy" :copy="transferCopy" @busy="transferBusy = $event"
      @transferred="transferDuplicated" @cancel="transferOpen = false"
    />
  </AppDialog>
  <ActionConfirmationDialog
    v-if="confirmation"
    v-model="confirmationOpen"
    :action="confirmation"
    @confirm="confirmAction"
  />
</template>

<style scoped>
.transactions-page {
  display: grid;
  gap: 22px;
}

.transaction-hero {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 18px;
  padding: 24px 26px;
  border: 1px solid var(--color-border);
  border-radius: 20px;
  background: linear-gradient(135deg,var(--color-surface),var(--color-page));
  box-shadow: var(--shadow-panel);
}

.section-kicker {
  margin: 0 0 6px;
  color: var(--color-link);
  font-size: 11px;
  font-weight: 800;
  letter-spacing: .12em;
}

.transaction-hero h2, .panel h3 {
  margin: 0;
  color: var(--color-text);
}

.transaction-hero p:not(.section-kicker) {
  margin: 7px 0 0;
  color: var(--color-muted);
  font-size: 14px;
}

.panel {
  border-radius: 18px;
}

.transaction-list {
  display: grid;
  gap: 3px;
  padding: 22px;
}

.transaction-list :deep(.caret-wrapper) {
  width: 24px;
  height: 24px;
  margin-inline-start: 4px;
  border-radius: 6px;
  vertical-align: middle;
}

.transaction-list :deep(.sort-caret) {
  width: 10px;
  height: 6px;
  left: 7px;
  border: 0;
  background: var(--color-muted);
  pointer-events: none;
}

.transaction-list :deep(.sort-caret.ascending) {
  top: 5px;
  clip-path: polygon(50% 0, 100% 100%, 0 100%);
}

.transaction-list :deep(.sort-caret.descending) {
  bottom: 5px;
  clip-path: polygon(0 0, 100% 0, 50% 100%);
}

.transaction-list :deep(th:is([aria-sort="ascending"], [aria-sort="descending"]) .caret-wrapper) {
  background: var(--color-action);
}

.transaction-list :deep(th[aria-sort="ascending"] .sort-caret.descending),
.transaction-list :deep(th[aria-sort="descending"] .sort-caret.ascending) {
  visibility: hidden;
}

.transaction-list :deep(th[aria-sort="ascending"] .sort-caret.ascending),
.transaction-list :deep(th[aria-sort="descending"] .sort-caret.descending) {
  top: 50%;
  bottom: auto;
  left: 50%;
  width: 12px;
  height: 8px;
  transform: translate(-50%, -50%);
  background: var(--color-on-action);
}

.panel-head {
  display: flex;
  justify-content: space-between;
  gap: 16px;
  align-items: flex-start;
}

.transaction-kind {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}

.count-badge {
  border-radius: 99px;
  padding: 7px 10px;
  background: var(--color-selected);
  color: var(--color-on-selected);
  font-size: 12px;
  font-weight: 700;
}

.modal-two-columns {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 14px;
}

@media(max-width:800px) {
  .transaction-hero {
    align-items: flex-start;
    flex-direction: column;
    padding: 21px;
  }

  .transaction-hero h2 {
    font-size: 25px;
  }

  .transaction-list {
    padding: 18px;
  }

  .modal-two-columns {
    grid-template-columns: 1fr;
  }
}

@media(max-width:440px) {
  .count-badge {
    font-size: 11px;
  }
}
</style>
