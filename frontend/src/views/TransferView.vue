<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { api, apiErrorMessage } from '@/api'
import { localDateInputValue } from '@/date'
import { t } from '@/i18n'
import type { Account } from '@/types'
import '@/locales/operationMessages'
const emit = defineEmits<{ transferred: [] }>()
const props = defineProps<{ budgetSpaceId?: string }>()

const accounts = ref<Account[]>([])
const done = ref('')
const error = ref('')
const refreshWarning = ref('')
const busy = ref(false)
const form = ref({ sourceAccountId: '', destinationAccountId: '', amount: 0, occurredOn: localDateInputValue(), description: '' })
const visibleAccounts = computed(() => accounts.value.filter(account => account.isActive !== false && (!props.budgetSpaceId || account.budgetSpaceId === props.budgetSpaceId)))

async function load(): Promise<void> {
  accounts.value = await api.accounts()
  if (!visibleAccounts.value.some(account => account.id === form.value.sourceAccountId))
    form.value.sourceAccountId = visibleAccounts.value[0]?.id ?? ''
  if (!visibleAccounts.value.some(account => account.id === form.value.destinationAccountId && account.id !== form.value.sourceAccountId))
    form.value.destinationAccountId = visibleAccounts.value.find(account => account.id !== form.value.sourceAccountId)?.id ?? ''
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
  try { await api.createTransfer(form.value) } catch (caughtError: unknown) {
    error.value = apiErrorMessage(caughtError, t('finance.transfer.createError'))
    busy.value = false
    return
  }
  done.value = t('finance.transfer.created')
  form.value.amount = 0
  emit('transferred')
  try { await load() } catch { refreshWarning.value = t('operations.refreshFailed') }
  finally { busy.value = false }
}

function refreshAccounts(): void { void load().catch(caughtError => { error.value = apiErrorMessage(caughtError, t('finance.transfer.loadError')) }) }
watch(() => props.budgetSpaceId, refreshAccounts)
onMounted(() => { window.addEventListener('grosik:accounts-changed', refreshAccounts); refreshAccounts() })
onBeforeUnmount(() => { window.removeEventListener('grosik:accounts-changed', refreshAccounts) })
</script>

<template>
  <section class="transfer-layout">
    <aside class="transfer-intro">
      <span class="transfer-kicker">{{ t('finance.transfer.kicker') }}</span>
      <h2>{{ t('finance.transfer.title') }}</h2>
      <p>{{ t('finance.transfer.subtitle') }}</p>
      <div class="transfer-note">
        <span aria-hidden="true">↔</span>
        <p>{{ t('finance.transfer.note') }}</p>
      </div>
    </aside>

    <section class="transfer-card" aria-labelledby="transfer-form-title">
      <div class="transfer-card-header">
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
            <el-select v-model="form.sourceAccountId" filterable><el-option v-for="account in visibleAccounts" :key="account.id" :value="account.id" :label="account.name" /></el-select>
          </label>
          <el-tooltip :content="t('finance.transfer.swapHint')" placement="top"><el-button class="transfer-arrow" circle type="primary" plain :aria-label="t('finance.transfer.swapHint')" @click="swapAccounts">⇄</el-button></el-tooltip>
          <label>
            <span>{{ t('finance.transfer.toAccount') }}</span>
            <el-select v-model="form.destinationAccountId" filterable><el-option v-for="account in visibleAccounts" :key="account.id" :value="account.id" :label="account.name" :disabled="account.id === form.sourceAccountId" /></el-select>
          </label>
        </div>

        <div class="transfer-details">
          <label>
            <span>{{ t('finance.transfer.amount') }}</span>
            <el-input v-model.number="form.amount" type="number" step="0.01"><template #suffix>{{ t('finance.transfer.currency') }}</template></el-input>
          </label>
          <label><span>{{ t('finance.transfer.date') }}</span><el-date-picker v-model="form.occurredOn" type="date" value-format="YYYY-MM-DD" /></label>
        </div>

        <label class="description-field"><span>{{ t('finance.transfer.description') }} <em>{{ t('finance.transfer.optional') }}</em></span><el-input v-model.trim="form.description" :placeholder="t('finance.transfer.descriptionPlaceholder')" /></label>
        <p v-if="error" class="notice">{{ error }}</p>
        <p v-if="refreshWarning" class="notice" role="alert">{{ refreshWarning }}</p>
        <div class="transfer-actions">
          <el-button type="primary" native-type="submit" class="transfer-submit" :disabled="busy || accounts.length < 2">{{ busy ? t('finance.transfer.saving') : t('finance.transfer.submit') }}</el-button>
          <p v-if="done" class="success">{{ done }}</p>
        </div>
      </form>
    </section>
  </section>
</template>

<style scoped>
.transfer-layout { display:grid; grid-template-columns:minmax(220px,.6fr) minmax(0,1.2fr); gap:28px; max-width:980px; align-items:start; }
.transfer-intro { padding:28px 8px 12px; }
.transfer-kicker,.section-eyebrow { display:block; color:#4d7cfe; font-size:11px; font-weight:800; letter-spacing:.12em; }
.transfer-intro h2,.transfer-card h2 { color:#172a4d; font-size:25px; line-height:1.14; margin:10px 0; }
.transfer-intro>p { color:#71809e; font-size:14px; line-height:1.65; margin:0; }
.transfer-note { display:flex; gap:10px; margin-top:28px; padding:14px; border-radius:13px; background:#eaf1ff; color:#425a85; }
.transfer-note span { display:grid; flex:0 0 30px; place-items:center; width:30px; height:30px; border-radius:9px; background:#fff; color:#1747ba; font-weight:800; }
.transfer-note p { margin:0; font-size:12px; line-height:1.55; }
.transfer-card { padding:28px; background:#fff; border:1px solid #e1e8fa; border-radius:18px; box-shadow:0 12px 34px #1038ab12; }
.transfer-card-header { display:flex; justify-content:space-between; gap:16px; align-items:flex-start; padding-bottom:22px; border-bottom:1px solid #edf1fb; }
.transfer-card h2 { font-size:20px; margin:7px 0 0; }
.transfer-mark { display:grid; place-items:center; flex:0 0 42px; width:42px; height:42px; border-radius:13px; background:#1038ab; color:#fff; font-size:20px; }
.transfer-card form { margin-top:24px; gap:20px; }
.account-pair { display:grid; grid-template-columns:minmax(0,1fr) 34px minmax(0,1fr); gap:12px; align-items:end; }
.account-pair label,.transfer-details label,.description-field { display:grid; gap:7px; color:#42536f; font-size:12px; font-weight:700; }
.transfer-arrow { display:grid; place-items:center; width:34px; height:40px; margin-bottom:1px; border-radius:11px; background:#edf3ff; color:#1747ba; font-size:18px; font-weight:800; }
.transfer-details { display:grid; grid-template-columns:minmax(0,.85fr) minmax(0,1.15fr); gap:16px; }
.amount-input { position:relative; }
.amount-input input { width:100%; padding-right:36px; font-size:16px; font-weight:700; }
.amount-input b { position:absolute; top:50%; right:13px; transform:translateY(-50%); color:#71809e; font-size:13px; }
.description-field em { color:#92a0b8; font-style:normal; font-weight:500; }
.transfer-actions { display:flex; align-items:center; gap:16px; margin-top:2px; }
.transfer-submit { min-width:174px; padding-inline:20px; }
.transfer-actions .success { margin:0; font-size:13px; }
@media (max-width:800px) { .transfer-layout { grid-template-columns:1fr; gap:4px; } .transfer-intro { padding:0 4px 20px; } .transfer-intro h2 { font-size:22px; } .transfer-note { margin-top:18px; } .transfer-card { padding:22px 18px; } }
@media (max-width:480px) { .account-pair,.transfer-details { grid-template-columns:1fr; gap:14px; } .transfer-arrow { transform:rotate(90deg); margin:0 auto; } .transfer-actions { align-items:stretch; flex-direction:column; } .transfer-submit { width:100%; } }
</style>
