<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { ElCheckbox, ElOptionGroup } from 'element-plus'
import { api, apiErrorMessage, type TransferCopy } from '@/shared/api/client'
import { appEvents } from '@/shared/lib/appEvents'
import { localDateInputValue } from '@/shared/lib/date'
import { t } from '@/shared/i18n/index'
import type { TransferAccount } from '@/shared/api/types'
import '@/shared/i18n/locales/operationMessages'
const emit = defineEmits<{ transferred: []; busy: [value: boolean]; cancel: [] }>()
const props = defineProps<{ budgetSpaceId?: string; copy?: TransferCopy }>()

const accounts = ref<TransferAccount[]>([])
const done = ref('')
const error = ref('')
const refreshWarning = ref('')
const busy = ref(false)
const form = ref({
  sourceAccountId: props.copy?.sourceAccountId ?? '',
  destinationAccountId: props.copy?.destinationAccountId ?? '',
  amount: props.copy?.amount ?? 0,
  occurredOn: localDateInputValue(),
  description: props.copy?.description ?? '',
  shareNote: props.copy?.shareNote ?? true,
})
const groups = computed(() => {
  const byWallet = new Map<string, { id: string; name: string; accounts: TransferAccount[] }>()
  for (const account of accounts.value) {
    const group = byWallet.get(account.budgetSpaceId) ?? { id: account.budgetSpaceId, name: account.budgetSpaceName, accounts: [] }
    group.accounts.push(account)
    byWallet.set(account.budgetSpaceId, group)
  }
  return [...byWallet.values()]
})
let loadVersion = 0

function accountLabel(account: TransferAccount): string { return `${account.budgetSpaceName} / ${account.name}` }

async function load(): Promise<void> {
  const version = ++loadVersion
  const loaded = await api.transferAccounts()
  if (version !== loadVersion) return
  accounts.value = loaded
  if (!loaded.some(account => account.id === form.value.sourceAccountId))
    form.value.sourceAccountId = props.copy ? '' : (loaded.find(account => account.budgetSpaceId === props.budgetSpaceId) ?? loaded[0])?.id ?? ''
  if (!loaded.some(account => account.id === form.value.destinationAccountId && account.id !== form.value.sourceAccountId)) {
    const source = loaded.find(account => account.id === form.value.sourceAccountId)
    form.value.destinationAccountId = props.copy ? '' : loaded.find(account => account.budgetSpaceId === source?.budgetSpaceId && account.id !== source?.id)?.id ?? ''
  }
}
function swapAccounts(): void { [form.value.sourceAccountId, form.value.destinationAccountId] = [form.value.destinationAccountId, form.value.sourceAccountId] }

async function save(): Promise<void> {
  if (busy.value) return
  error.value = ''
  done.value = ''
  refreshWarning.value = ''
  if (form.value.sourceAccountId === form.value.destinationAccountId) { error.value = t('finance.transfer.sameAccounts'); return }
  if (!form.value.sourceAccountId || !form.value.destinationAccountId) { error.value = t('finance.transfer.missingAccounts'); return }
  if (!Number.isFinite(form.value.amount) || form.value.amount < 0.01) { error.value = t('finance.transfer.invalidAmount'); return }
  busy.value = true
  emit('busy', true)
  try {
    try { await api.createTransfer({ ...form.value }) } catch (caughtError: unknown) {
      error.value = apiErrorMessage(caughtError, t('finance.transfer.createError'))
      await load().catch(() => undefined)
      return
    }
    done.value = t('finance.transfer.created')
    form.value.amount = 0
    form.value.description = ''
    emit('transferred')
    if (!props.copy) {
      try { await load() } catch { refreshWarning.value = t('operations.refreshFailed') }
    }
  } finally {
    busy.value = false
    emit('busy', false)
  }
}

function refreshAccounts(): void { void load().catch(caughtError => { error.value = apiErrorMessage(caughtError, t('finance.transfer.loadError')) }) }
watch(() => props.budgetSpaceId, refreshAccounts)
onMounted(() => {
  window.addEventListener(appEvents.accountsChanged, refreshAccounts)
  window.addEventListener('focus', refreshAccounts)
  refreshAccounts()
})
onBeforeUnmount(() => {
  window.removeEventListener(appEvents.accountsChanged, refreshAccounts)
  window.removeEventListener('focus', refreshAccounts)
})
</script>

<template>
  <section :class="copy ? 'transfer-copy' : 'transfer-layout'">
    <aside v-if="!copy" class="transfer-intro">
      <span class="transfer-kicker">{{ t('finance.transfer.kicker') }}</span>
      <h2>{{ t('finance.transfer.title') }}</h2>
      <p>{{ t('finance.transfer.subtitle') }}</p>
      <div class="transfer-note">
        <span aria-hidden="true">↔</span>
        <p>{{ t('finance.transfer.note') }}</p>
      </div>
    </aside>

    <section :class="{ 'transfer-card': !copy }" :aria-labelledby="copy ? undefined : 'transfer-form-title'">
      <div v-if="!copy" class="transfer-card-header">
        <div>
          <span class="section-eyebrow">{{ t('finance.transfer.formKicker') }}</span>
          <h2 id="transfer-form-title">{{ t('finance.transfer.formTitle') }}</h2>
        </div>
        <span class="transfer-mark" aria-hidden="true">⇄</span>
      </div>

      <form novalidate @submit.prevent="save">
        <div class="account-pair">
          <label>
            <span>{{ t('finance.transfer.fromAccount') }}</span>
            <el-select v-model="form.sourceAccountId" filterable :disabled="busy">
              <ElOptionGroup v-for="group in groups" :key="group.id" :label="group.name">
                <el-option v-for="account in group.accounts" :key="account.id" :value="account.id" :label="accountLabel(account)" :disabled="account.id === form.destinationAccountId">{{ account.name }}</el-option>
              </ElOptionGroup>
            </el-select>
          </label>
          <el-button class="transfer-arrow" circle type="primary" plain :aria-label="t('finance.transfer.swapHint')" :title="t('finance.transfer.swapHint')" :disabled="busy || !form.sourceAccountId || !form.destinationAccountId" @click="swapAccounts">⇄</el-button>
          <label>
            <span>{{ t('finance.transfer.toAccount') }}</span>
            <el-select v-model="form.destinationAccountId" filterable :disabled="busy">
              <ElOptionGroup v-for="group in groups" :key="group.id" :label="group.name">
                <el-option v-for="account in group.accounts" :key="account.id" :value="account.id" :label="accountLabel(account)" :disabled="account.id === form.sourceAccountId">{{ account.name }}</el-option>
              </ElOptionGroup>
            </el-select>
          </label>
        </div>

        <div class="transfer-details">
          <label>
            <span>{{ t('finance.transfer.amount') }}</span>
            <el-input v-model.number="form.amount" type="number" step="0.01" :disabled="busy"><template #suffix>{{ t('finance.transfer.currency') }}</template></el-input>
          </label>
          <label><span>{{ t('finance.transfer.date') }}</span><el-date-picker v-model="form.occurredOn" type="date" value-format="YYYY-MM-DD" :disabled="busy" /></label>
        </div>

        <label class="description-field">
          <span>{{ t('sharing.transferNote') }} <em>{{ t('finance.transfer.optional') }}</em></span>
          <el-input v-model.trim="form.description" :placeholder="t('finance.transfer.descriptionPlaceholder')"
            :aria-describedby="form.shareNote ? 'transfer-note-hint' : undefined" :disabled="busy" />
          <span v-if="form.shareNote" id="transfer-note-hint" class="muted">{{ t('sharing.transferNoteHint') }}</span>
        </label>
        <ElCheckbox v-if="copy" v-model="form.shareNote" :disabled="busy">{{ t('transactionTools.shareTransferNote') }}</ElCheckbox>
        <p v-if="error" class="notice">{{ error }}</p>
        <p v-if="refreshWarning" class="notice" role="alert">{{ refreshWarning }}</p>
        <div class="transfer-actions">
          <el-button v-if="copy" :disabled="busy" @click="emit('cancel')">{{ t('finance.transactions.cancel') }}</el-button>
          <el-button type="primary" native-type="submit" class="transfer-submit" :disabled="busy || accounts.length < 2 || !form.sourceAccountId || !form.destinationAccountId">{{ busy ? t('finance.transfer.saving') : t('finance.transfer.submit') }}</el-button>
          <p v-if="done" class="success">{{ done }}</p>
        </div>
      </form>
    </section>
  </section>
</template>

<style scoped>
.transfer-layout {
  display: grid;
  grid-template-columns: minmax(220px,.6fr) minmax(0,1.2fr);
  gap: 28px;
  max-width: 980px;
  align-items: start;
}

.transfer-intro {
  padding: 28px 8px 12px;
}

.transfer-kicker, .section-eyebrow {
  display: block;
  color: var(--color-link);
  font-size: 11px;
  font-weight: 800;
  letter-spacing: .12em;
}

.transfer-intro h2, .transfer-card h2 {
  color: var(--color-text);
  font-size: 25px;
  line-height: 1.14;
  margin: 10px 0;
}

.transfer-intro>p {
  color: var(--color-muted);
  font-size: 14px;
  line-height: 1.65;
  margin: 0;
}

.transfer-note {
  display: flex;
  gap: 10px;
  margin-top: 28px;
  padding: 14px;
  border-radius: 13px;
  background: var(--color-transfer-soft);
  color: var(--color-transfer);
}

.transfer-note span {
  display: grid;
  flex: 0 0 30px;
  place-items: center;
  width: 30px;
  height: 30px;
  border-radius: 9px;
  background: var(--color-surface);
  color: var(--color-transfer);
  font-weight: 800;
}

.transfer-note p {
  margin: 0;
  font-size: 12px;
  line-height: 1.55;
}

.transfer-card {
  padding: 28px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: 18px;
  box-shadow: var(--shadow-panel);
}

.transfer-card-header {
  display: flex;
  justify-content: space-between;
  gap: 16px;
  align-items: flex-start;
  padding-bottom: 22px;
  border-bottom: 1px solid var(--color-border);
}

.transfer-card h2 {
  font-size: 20px;
  margin: 7px 0 0;
}

.transfer-mark {
  display: grid;
  place-items: center;
  flex: 0 0 42px;
  width: 42px;
  height: 42px;
  border-radius: 13px;
  background: var(--color-transfer-soft);
  color: var(--color-transfer);
  font-size: 20px;
}

.transfer-card form {
  margin-top: 24px;
  gap: 20px;
}

.account-pair {
  display: grid;
  grid-template-columns: minmax(0,1fr) 34px minmax(0,1fr);
  gap: 12px;
  align-items: end;
}

.account-pair label, .transfer-details label, .description-field {
  display: grid;
  gap: 7px;
  color: var(--color-muted);
  font-size: 12px;
  font-weight: 700;
}

.transfer-arrow {
  display: grid;
  place-items: center;
  width: 34px;
  height: 40px;
  margin-bottom: 1px;
  border-radius: 11px;
  background: var(--color-transfer-soft);
  color: var(--color-transfer);
  font-size: 18px;
  font-weight: 800;
}

.transfer-details {
  display: grid;
  grid-template-columns: minmax(0,.85fr) minmax(0,1.15fr);
  gap: 16px;
}

.amount-input {
  position: relative;
}

.amount-input input {
  width: 100%;
  padding-right: 36px;
  font-size: 16px;
  font-weight: 700;
}

.amount-input b {
  position: absolute;
  top: 50%;
  right: 13px;
  transform: translateY(-50%);
  color: var(--color-muted);
  font-size: 13px;
}

.description-field em {
  color: var(--color-muted);
  font-style: normal;
  font-weight: 500;
}

.transfer-actions {
  display: flex;
  align-items: center;
  gap: 16px;
  margin-top: 2px;
}

.transfer-submit {
  min-width: 174px;
  padding-inline: 20px;
}

.transfer-actions .success {
  margin: 0;
  font-size: 13px;
}

@media (max-width:800px) {
  .transfer-layout {
    grid-template-columns: 1fr;
    gap: 4px;
  }

  .transfer-intro {
    padding: 0 4px 20px;
  }

  .transfer-intro h2 {
    font-size: 22px;
  }

  .transfer-note {
    margin-top: 18px;
  }

  .transfer-card {
    padding: 22px 18px;
  }
}

@media (max-width:480px) {
  .account-pair, .transfer-details {
    grid-template-columns: 1fr;
    gap: 14px;
  }

  .transfer-arrow {
    transform: rotate(90deg);
    margin: 0 auto;
  }

  .transfer-actions {
    align-items: stretch;
    flex-direction: column;
  }

  .transfer-submit {
    width: 100%;
  }
}
</style>
