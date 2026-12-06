<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { CalendarClock, ReceiptText } from '@lucide/vue'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import { walletPlanningApi, type BillFrequency, type BillOccurrence, type BillSchedule } from '@/features/wallet/api/planning'
import { formatWalletDay, walletDateToday } from '@/features/wallet/lib/planningDate'
import { api, ApiError, apiErrorMessage } from '@/shared/api/client'
import type { Account, Category } from '@/shared/api/types'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import { formatMoney, t } from '@/shared/i18n/index'
import '@/shared/i18n/locales/walletPlanning'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import AppDialog from '@/shared/ui/AppDialog.vue'
import RowActions from '@/shared/ui/RowActions.vue'

const router = useRouter()
const { activeId } = storeToRefs(useBudgetSpace())
const rules = ref<BillSchedule[]>([])
const occurrences = ref<BillOccurrence[]>([])
const accounts = ref<Account[]>([])
const expenseCategories = ref<Category[]>([])
const today = ref(walletDateToday())
const loading = ref(false)
const busy = ref(false)
const loadError = ref('')
const actionError = ref('')
const status = ref('')
const ruleOpen = ref(false)
const paymentOpen = ref(false)
const formError = ref('')
const editing = ref<BillSchedule | null>(null)
const paying = ref<BillOccurrence | null>(null)
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()
const frequencies: BillFrequency[] = ['weekly', 'monthly', 'yearly']
const ruleDraft = ref({
  name: '',
  amount: '' as number | string,
  accountId: '',
  categoryId: '',
  firstDueOn: today.value,
  frequency: 'monthly' as BillFrequency,
})
const paymentDraft = ref({ amount: '' as number | string, occurredOn: today.value })
const canCreate = computed(() => accounts.value.length > 0 && expenseCategories.value.length > 0)
const groups = computed(() => [
  { title: 'recurringBills.overdue', empty: 'recurringBills.noOverdue', items: occurrences.value.filter(item => item.dueOn < today.value) },
  { title: 'recurringBills.upcoming', empty: 'recurringBills.noUpcoming', items: occurrences.value.filter(item => item.dueOn >= today.value) },
])
let loadVersion = 0

function categoryLabel(category: Category): string {
  const parent = expenseCategories.value.find(item => item.id === category.parentCategoryId)
  return parent ? `${parent.name} / ${category.name}` : category.name
}

async function load(): Promise<void> {
  const walletId = activeId.value
  const version = ++loadVersion
  if (!walletId) return
  today.value = walletDateToday()
  loading.value = true
  loadError.value = ''
  try {
    const [result, availableAccounts, categories] = await Promise.all([
      walletPlanningApi.recurringBills(walletId),
      api.accounts(walletId),
      api.categories(walletId),
    ])
    if (version !== loadVersion) return
    accounts.value = availableAccounts.filter(account => account.isActive)
    expenseCategories.value = categories.filter(category => category.isActive && category.appliesTo === 'expense')
    rules.value = result.rules
    occurrences.value = result.occurrences
  } catch (failure) {
    if (version === loadVersion) loadError.value = apiErrorMessage(failure, t('recurringBills.loadError'))
  } finally {
    if (version === loadVersion) loading.value = false
  }
}

watch(activeId, () => {
  rules.value = []
  occurrences.value = []
  accounts.value = []
  expenseCategories.value = []
  status.value = ''
  actionError.value = ''
  void load()
}, { immediate: true })

function openRule(rule?: BillSchedule): void {
  today.value = walletDateToday()
  editing.value = rule ?? null
  formError.value = ''
  ruleDraft.value = {
    name: rule?.name ?? '',
    amount: rule?.amount ?? '',
    accountId: rule ? accounts.value.find(account => account.id === rule.accountId)?.id ?? '' : accounts.value[0]?.id ?? '',
    categoryId: rule ? expenseCategories.value.find(category => category.id === rule.categoryId)?.id ?? '' : expenseCategories.value[0]?.id ?? '',
    firstDueOn: rule?.firstDueOn ?? today.value,
    frequency: rule?.frequency ?? 'monthly',
  }
  ruleOpen.value = true
}

function openPayment(item: BillOccurrence): void {
  if (!item.canPay) return
  today.value = walletDateToday()
  paying.value = item
  formError.value = ''
  paymentDraft.value = { amount: item.amount, occurredOn: today.value }
  paymentOpen.value = true
}

async function update(action: () => Promise<void>, successKey: string, failureMessage = actionError): Promise<void> {
  if (busy.value) return
  busy.value = true
  status.value = ''
  actionError.value = ''
  failureMessage.value = ''
  try {
    await action()
    ruleOpen.value = false
    paymentOpen.value = false
    status.value = t(successKey)
    await load()
  } catch (failure) {
    if (failure instanceof ApiError && (failure.status === 409 || failure.status === 404)) {
      ruleOpen.value = false
      paymentOpen.value = false
      actionError.value = t('walletPlanning.conflict')
      await load()
    } else {
      failureMessage.value = apiErrorMessage(failure, t('recurringBills.saveError'))
    }
  } finally {
    busy.value = false
  }
}

function saveRule(): void {
  const input = ruleDraft.value
  const amount = Number(input.amount)
  const rule = editing.value ?? undefined
  if (!input.name.trim() || !input.accountId || !input.categoryId || !input.firstDueOn ||
      (!rule && input.firstDueOn < walletDateToday())) {
    formError.value = t('recurringBills.invalidRule')
    return
  }
  if (!Number.isFinite(amount) || amount <= 0) {
    formError.value = t('walletPlanning.amountInvalid')
    return
  }
  void update(
    () => walletPlanningApi.saveBill(activeId.value, { ...input, name: input.name.trim(), amount }, rule),
    'recurringBills.saved',
    formError,
  )
}

function pay(): void {
  const item = paying.value
  if (!item) return
  const { occurredOn } = paymentDraft.value
  const amount = Number(paymentDraft.value.amount)
  if (!occurredOn || occurredOn > walletDateToday()) {
    formError.value = t('recurringBills.invalidPaymentDate')
    return
  }
  if (!Number.isFinite(amount) || amount <= 0) {
    formError.value = t('walletPlanning.amountInvalid')
    return
  }
  void update(
    () => walletPlanningApi.resolveBill(activeId.value, item, { status: 'paid', version: item.version, occurredOn, amount }),
    'recurringBills.paid',
    formError,
  )
}

function skip(item: BillOccurrence): void {
  requestConfirmation({
    title: t('recurringBills.skipTitle'),
    description: t('recurringBills.skipHelp'),
    subject: `${item.name} · ${formatWalletDay(item.dueOn)}`,
    confirmLabel: t('recurringBills.skip'),
    run: () => update(
      () => walletPlanningApi.resolveBill(activeId.value, item, { status: 'skipped', version: item.version }),
      'recurringBills.skipped',
    ),
  })
}

function endRule(rule: BillSchedule): void {
  requestConfirmation({
    title: t('recurringBills.endTitle'),
    description: t('recurringBills.endHelp'),
    subject: rule.name,
    confirmLabel: t('recurringBills.end'),
    run: () => update(() => walletPlanningApi.endBill(activeId.value, rule), 'recurringBills.ended'),
  })
}
</script>

<template>
  <div class="bills-page">
    <p class="muted bill-intro">{{ t('recurringBills.intro') }}</p>
    <div v-if="status" class="success" role="status">{{ status }}</div>
    <div v-if="actionError" class="notice" role="alert">{{ actionError }}</div>
    <p v-if="loading" class="muted" role="status">{{ t('walletPlanning.loading') }}</p>
    <div v-else-if="loadError" class="notice" role="alert">
      {{ loadError }} <el-button @click="load">{{ t('walletPlanning.retry') }}</el-button>
    </div>
    <template v-else>
      <section v-for="group in groups" :key="group.title" class="panel">
        <div class="panel-title"><h2>{{ t(group.title) }}</h2></div>
        <ul v-if="group.items.length" class="bill-list">
          <li v-for="item in group.items" :key="`${item.billId}-${item.dueOn}`" class="bill-row">
            <div class="bill-name">
              <strong>{{ item.name }}</strong>
              <small>{{ t('recurringBills.due') }} · <time :datetime="item.dueOn">{{ formatWalletDay(item.dueOn) }}</time></small>
              <small v-if="!item.canPay">{{ t('recurringBills.payUnavailable') }}</small>
            </div>
            <strong class="bill-amount">{{ formatMoney(item.amount) }}</strong>
            <div class="bill-actions">
              <el-button type="primary" :disabled="busy || !item.canPay" @click="openPayment(item)">{{ t('recurringBills.pay') }}</el-button>
              <el-button :disabled="busy" @click="skip(item)">{{ t('recurringBills.skip') }}</el-button>
            </div>
          </li>
        </ul>
        <p v-else class="empty">{{ t(group.empty) }}</p>
      </section>

      <section class="panel">
        <div class="panel-title">
          <h2>{{ t('recurringBills.rules') }}</h2>
          <el-button type="primary" :disabled="busy || !canCreate" @click="openRule()">{{ t('recurringBills.add') }}</el-button>
        </div>
        <p v-if="!canCreate" class="notice">{{ t('recurringBills.needAccountCategory') }}</p>
        <ul v-if="rules.length" class="bill-list">
          <li v-for="rule in rules" :key="rule.id" class="bill-row">
            <div class="bill-name">
              <strong>{{ rule.name }}</strong>
              <small>{{ t(`recurringBills.${rule.frequency}`) }} · {{ t('recurringBills.firstDue') }} {{ formatWalletDay(rule.firstDueOn) }}</small>
            </div>
            <strong class="bill-amount">{{ formatMoney(rule.amount) }}</strong>
            <div class="bill-actions">
              <RowActions
                v-if="!busy"
                :row-name="rule.name"
                :actions="[
                  { label: t('walletPlanning.edit'), run: () => openRule(rule) },
                  { label: t('nav.notifications'), run: () => router.push({ path: '/notifications', query: { bill: rule.id } }) },
                  { label: t('recurringBills.end'), run: () => endRule(rule), danger: true },
                ]"
              />
            </div>
          </li>
        </ul>
        <p v-else class="empty">{{ t('recurringBills.noRules') }}</p>
      </section>
    </template>
  </div>

  <AppDialog
    v-model="ruleOpen"
    :title="t(editing ? 'recurringBills.editTitle' : 'recurringBills.add')"
    :description="t(editing ? 'recurringBills.editHelp' : 'recurringBills.formHelp')"
    :icon="CalendarClock"
    :busy="busy"
  >
    <form class="app-dialog-form bill-form" novalidate @submit.prevent="saveRule">
      <label>{{ t('recurringBills.name') }}<el-input v-model="ruleDraft.name" required /></label>
      <div class="bill-fields">
        <label>{{ t('walletPlanning.amount') }}<el-input v-model="ruleDraft.amount" type="number" inputmode="decimal" min="0.01" step="0.01" required /></label>
        <label>{{ t('recurringBills.frequency') }}
          <el-select v-model="ruleDraft.frequency">
            <el-option v-for="frequency in frequencies" :key="frequency" :label="t(`recurringBills.${frequency}`)" :value="frequency" />
          </el-select>
        </label>
      </div>
      <div class="bill-fields">
        <label>{{ t('walletPlanning.account') }}
          <el-select v-model="ruleDraft.accountId" filterable>
            <el-option v-for="account in accounts" :key="account.id" :label="account.name" :value="account.id" />
          </el-select>
        </label>
        <label>{{ t('walletPlanning.category') }}
          <el-select v-model="ruleDraft.categoryId" filterable>
            <el-option v-for="category in expenseCategories" :key="category.id" :label="categoryLabel(category)" :value="category.id" />
          </el-select>
        </label>
      </div>
      <label>{{ t('recurringBills.firstDue') }}<input v-model="ruleDraft.firstDueOn" type="date" :min="editing ? undefined : today" required /></label>
      <p v-if="formError" class="notice" role="alert">{{ formError }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="busy" @click="ruleOpen = false">{{ t('walletPlanning.close') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="busy" :disabled="!canCreate">{{ t('walletPlanning.save') }}</el-button>
      </div>
    </form>
  </AppDialog>

  <AppDialog
    v-if="paying"
    v-model="paymentOpen"
    :title="t('recurringBills.pay')"
    :description="t('recurringBills.payHelp', { name: paying.name })"
    :icon="ReceiptText"
    :busy="busy"
  >
    <form class="app-dialog-form bill-form" novalidate @submit.prevent="pay">
      <div class="bill-fields">
        <label>{{ t('walletPlanning.amount') }}<el-input v-model="paymentDraft.amount" type="number" inputmode="decimal" min="0.01" step="0.01" required /></label>
        <label>{{ t('recurringBills.paidOn') }}<input v-model="paymentDraft.occurredOn" type="date" :max="today" required /></label>
      </div>
      <p v-if="formError" class="notice" role="alert">{{ formError }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="busy" @click="paymentOpen = false">{{ t('walletPlanning.close') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="busy">{{ t('recurringBills.pay') }}</el-button>
      </div>
    </form>
  </AppDialog>

  <ActionConfirmationDialog v-if="confirmation" v-model="confirmationOpen" :action="confirmation" @confirm="confirmAction" />
</template>

<style scoped>
.bills-page {
  display: grid;
  gap: 18px;
}

.bill-intro { margin: 0; }

.panel-title {
  flex-wrap: wrap;
}

.panel-title h2 {
  margin: 0;
}

.bill-list {
  list-style: none;
  padding: 0;
  margin: 0;
}

.bill-row {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(7rem, auto) auto;
  gap: 12px;
  align-items: center;
  padding-block: 12px;
  border-bottom: 1px solid var(--color-border);
}

.bill-row:last-child {
  border-bottom: none;
}

.bill-name {
  display: grid;
  gap: 4px;
  overflow-wrap: anywhere;
}

.bill-name small {
  color: var(--color-muted);
}

.bill-amount {
  text-align: right;
  font-variant-numeric: tabular-nums;
  overflow-wrap: anywhere;
}

.bill-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  flex-wrap: wrap;
  min-width: 44px;
}

.bill-actions > .el-button {
  margin: 0;
}

.bill-fields {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
}

.bill-form label, .bill-form input {
  min-width: 0;
}

.bill-form input[type="date"] {
  min-height: 44px;
  width: 100%;
}

@media (max-width: 679.98px) {
  .bill-row {
    grid-template-columns: minmax(0, 1fr) auto;
  }

  .bill-actions {
    grid-column: 1 / -1;
    justify-content: flex-start;
  }

  .bill-fields {
    grid-template-columns: 1fr;
  }
}
</style>
