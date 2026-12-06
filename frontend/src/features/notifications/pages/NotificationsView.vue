<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { Bell } from '@lucide/vue'
import { useRoute, useRouter } from 'vue-router'
import { formatWalletDay, walletDateToday } from '@/features/wallet/lib/planningDate'
import { ApiError, apiErrorMessage } from '@/shared/api/client'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import { locale, t } from '@/shared/i18n/index'
import '@/shared/i18n/locales/notifications'
import '@/shared/i18n/locales/walletPlanning'
import { storageKeys } from '@/shared/lib/browserStorage'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import AppDialog from '@/shared/ui/AppDialog.vue'
import InfoTooltip from '@/shared/ui/InfoTooltip.vue'
import { notificationsApi, type BillReminder, type NotificationDevice, type NotificationPanel,
  type NotificationSettings, type PersonalReminder, type ReminderRule } from '../api'
import { registerPush, supportsPush, unsubscribeCurrentDevice } from '../push'

const route = useRoute()
const router = useRouter()
const panel = ref<NotificationPanel | null>(null)
const loading = ref(true)
const busy = ref(false)
const loadError = ref('')
const error = ref('')
const status = ref('')
const settingsSaving = ref(false)
const settingsFeedback = ref<{ message: string; error: boolean }>()
const reminderSaved = ref<'bill' | 'personal'>()
const deviceName = ref('')
const currentDevice = ref(localStorage.getItem(storageKeys.notificationDevice))
const pushSupported = supportsPush()
const settings = ref<NotificationSettings>({ email: false, push: false, sendTime: '09:00', language: locale.value })
const editorOpen = ref(false)
const editorError = ref('')
const editingBill = ref<BillReminder | null>(null)
const editingReminder = ref<PersonalReminder | null>(null)
type LeadUnit = 'days' | 'months'
interface LeadDraft {
  id: number
  quantity: number | ''
  unit: LeadUnit
  email: boolean
  push: boolean
}
const draft = ref<{ name: string; dueOn: string; rules: LeadDraft[] }>({ name: '', dueOn: '', rules: [] })
let nextRuleId = 0
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()

function leadDraft(rule: ReminderRule): LeadDraft {
  const months = rule.monthsBefore ?? (rule.calendarMonth ? 1 : 0)
  return { id: nextRuleId++, quantity: months || rule.daysBefore, unit: months ? 'months' : 'days',
    email: rule.email, push: rule.push }
}

function leadLabel(quantity: number, unit: LeadUnit): string {
  if (unit === 'months') {
    if (quantity === 1) return t('notifications.monthBefore')
    return t(quantity <= 4 ? 'notifications.fewMonthsBefore' : 'notifications.monthsBefore', { months: quantity })
  }
  if (quantity === 0) return t('notifications.onDueDate')
  if (quantity === 1) return t('notifications.dayBefore')
  return t('notifications.daysBefore', { days: quantity })
}

function ruleSummary(rules: ReminderRule[]): string {
  return rules.map(rule => {
    const months = rule.monthsBefore ?? (rule.calendarMonth ? 1 : 0)
    const channels = [rule.email && t('notifications.email'), rule.push && t('notifications.push')].filter(Boolean)
    return `${leadLabel(months || rule.daysBefore, months ? 'months' : 'days')} (${channels.join(', ')})`
  }).join(' · ')
}

const showLeadTimes = computed(() => Boolean(editingBill.value || editingReminder.value?.rules.some(
  rule => rule.daysBefore > 0 || rule.calendarMonth || rule.monthsBefore,
)))
const maxMonths = computed(() => editingBill.value ? 12 : 1)
const leadToAdd = computed(() => {
  const used = new Set(draft.value.rules.map(rule => `${rule.unit}:${rule.quantity}`))
  for (const days of [3, ...Array.from({ length: 32 }, (_, index) => index)]) {
    if (!used.has(`days:${days}`)) return { quantity: days, unit: 'days' as const }
  }
  for (let months = 1; months <= maxMonths.value; months++) {
    if (!used.has(`months:${months}`)) return { quantity: months, unit: 'months' as const }
  }
  return null
})

function addRule(): void {
  const lead = leadToAdd.value
  if (lead) draft.value.rules.push({ ...lead, id: nextRuleId++, email: true, push: false })
}

function changeUnit(rule: LeadDraft, unit: LeadUnit): void {
  rule.unit = unit
  if (unit === 'months' && rule.quantity !== '')
    rule.quantity = Math.min(maxMonths.value, Math.max(1, rule.quantity))
}

async function load(): Promise<void> {
  loading.value = true
  loadError.value = ''
  try {
    const result = await notificationsApi.get()
    panel.value = result
    settings.value = { ...result.settings, sendTime: result.settings.sendTime.slice(0, 5) }
  } catch (caught: unknown) {
    loadError.value = apiErrorMessage(caught, t('notifications.loadError'))
  } finally { loading.value = false }
}

function openBill(bill: BillReminder): void {
  editingBill.value = bill
  editingReminder.value = null
  draft.value = { name: bill.name, dueOn: '', rules: bill.rules.map(leadDraft) }
  editorError.value = ''
  editorOpen.value = true
}

function openPersonal(item?: PersonalReminder): void {
  editingBill.value = null
  editingReminder.value = item ?? null
  const rules = item?.rules ?? [{ daysBefore: 0, calendarMonth: false, email: true, push: false }]
  draft.value = { name: item?.name ?? '', dueOn: item?.dueOn ?? walletDateToday(),
    rules: rules.map(leadDraft) }
  editorError.value = ''
  editorOpen.value = true
}

async function run(action: () => Promise<void>, success = ''): Promise<void> {
  if (busy.value) return
  busy.value = true
  error.value = ''
  status.value = ''
  try {
    await action()
    status.value = success
  } catch (caught: unknown) {
    error.value = caught instanceof Error && !(caught instanceof ApiError)
      ? caught.message : apiErrorMessage(caught, t('notifications.saveError'))
  } finally { busy.value = false }
}

async function saveSettings(): Promise<void> {
  if (settingsSaving.value) return
  settingsSaving.value = true
  try {
    await notificationsApi.settings({ ...settings.value, language: locale.value, sendTime: `${settings.value.sendTime}:00` })
    settingsFeedback.value = { message: t('notifications.saved'), error: false }
  } catch (caught: unknown) {
    settingsFeedback.value = { message: apiErrorMessage(caught, t('notifications.saveError')), error: true }
  } finally { settingsSaving.value = false }
}

async function saveReminder(): Promise<void> {
  if (busy.value || !panel.value) return
  const { name, dueOn, rules } = draft.value
  if ((!editingBill.value && rules.length === 0) || rules.some(rule => !rule.email && !rule.push)) {
    editorError.value = t('notifications.rulesRequired')
    return
  }
  if (rules.some(({ quantity, unit }) => typeof quantity !== 'number' || !Number.isInteger(quantity) ||
      (unit === 'days' ? (quantity < 0 || quantity > 31) : (quantity < 1 || quantity > maxMonths.value))) ||
      new Set(rules.map(rule => `${rule.unit}:${rule.quantity}`)).size !== rules.length) {
    editorError.value = t(editingBill.value ? 'notifications.invalidBillLead' : 'notifications.invalidPersonalLead')
    return
  }
  const savedRules: ReminderRule[] = rules.map(({ quantity, unit, email, push }) => {
    const amount = Number(quantity)
    if (unit === 'days') return { daysBefore: amount, calendarMonth: false, email, push }
    if (amount === 1) return { daysBefore: 0, calendarMonth: true, email, push }
    return { daysBefore: 0, calendarMonth: false, monthsBefore: amount, email, push }
  })
  busy.value = true
  editorError.value = ''
  try {
    if (editingBill.value) {
      await notificationsApi.bill(editingBill.value.id, savedRules)
      editingBill.value.rules = savedRules
      reminderSaved.value = 'bill'
    } else {
      const saved = await notificationsApi.reminder(editingReminder.value?.id, { name, dueOn, rules: savedRules })
      panel.value.reminders = [...panel.value.reminders.filter(item => item.id !== saved.id), saved]
        .sort((left, right) => left.dueOn.localeCompare(right.dueOn) || left.name.localeCompare(right.name))
      reminderSaved.value = 'personal'
    }
    editorOpen.value = false
  } catch (caught: unknown) {
    editorError.value = apiErrorMessage(caught, t('notifications.saveError'))
  } finally { busy.value = false }
}

function enablePush(): void {
  const key = panel.value?.pushPublicKey
  if (!key || !pushSupported) return
  void run(async () => {
    const device = await registerPush(key, deviceName.value.trim() || t('notifications.thisDevice'))
    currentDevice.value = device.id
    localStorage.setItem(storageKeys.notificationDevice, device.id)
    if (panel.value)
      panel.value.devices = [device, ...panel.value.devices.filter(item => item.id !== device.id)]
    deviceName.value = ''
  }, t('notifications.deviceEnabled'))
}

function removeDevice(device: NotificationDevice): void {
  requestConfirmation({
    title: t('notifications.removeDeviceTitle'),
    description: t('notifications.removeDeviceHelp'),
    subject: device.label,
    confirmLabel: t('notifications.removeDevice'),
    run: () => run(async () => {
      await notificationsApi.deleteDevice(device.id)
      if (panel.value) panel.value.devices = panel.value.devices.filter(item => item.id !== device.id)
      if (currentDevice.value === device.id) {
        currentDevice.value = null
        localStorage.removeItem(storageKeys.notificationDevice)
        await unsubscribeCurrentDevice().catch(() => undefined)
      }
    }),
  })
}

function removeReminder(item: PersonalReminder): void {
  requestConfirmation({
    title: t('notifications.deletePersonalTitle'),
    description: t('notifications.deletePersonalHelp'),
    subject: item.name,
    confirmLabel: t('finance.transactions.delete'),
    run: () => run(async () => {
      await notificationsApi.deleteReminder(item.id)
      if (panel.value) panel.value.reminders = panel.value.reminders.filter(reminder => reminder.id !== item.id)
    }),
  })
}

onMounted(load)
watch([panel, () => route.query.bill], ([result, billId]) => {
  if (!result || typeof billId !== 'string') return
  const bill = result.bills.find(item => item.id === billId)
  if (bill) openBill(bill)
  else error.value = t('notifications.billUnavailable')
  void router.replace({ path: route.path })
})
</script>

<template>
  <div class="notifications-page">
    <p v-if="loading" role="status">{{ t('walletPlanning.loading') }}</p>
    <div v-if="loadError" class="notice" role="alert">
      {{ loadError }} <el-button text @click="load">{{ t('walletPlanning.retry') }}</el-button>
    </div>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
    <p v-if="status" class="success" role="status">{{ status }}</p>

    <template v-if="panel">
      <div class="delivery-panels">
        <section class="panel">
          <h2>{{ t('notifications.channels') }}</h2>
          <form class="delivery-settings" @submit.prevent="saveSettings">
            <label class="channel"><input v-model="settings.email" type="checkbox" :disabled="settingsSaving" /> {{ t('notifications.email') }}</label>
            <span v-if="panel.emailAddress" class="muted delivery-address">{{ panel.emailAddress }}</span>
            <label class="channel"><input v-model="settings.push" type="checkbox" :disabled="settingsSaving || !panel.pushPublicKey" /> {{ t('notifications.push') }}</label>
            <label class="time-field">
              {{ t('notifications.time') }}
              <input v-model="settings.sendTime" type="time" required :disabled="settingsSaving" />
            </label>
            <el-button type="primary" native-type="submit" :loading="settingsSaving">{{ t('walletPlanning.save') }}</el-button>
            <div class="settings-feedback">
              <p v-if="settingsFeedback?.error" class="notice" role="alert">{{ settingsFeedback.message }}</p>
              <p v-else class="success" role="status">{{ settingsFeedback?.message }}</p>
            </div>
          </form>
        </section>

        <section class="panel">
          <div class="device-heading">
            <h2>{{ t('notifications.devices') }}</h2>
            <InfoTooltip
              :label="t('notifications.pushHelpTitle')"
              :text="[t('notifications.pushHelpEnable'), t('notifications.permissionDenied')].join('\n\n')"
            />
          </div>
          <p class="muted">{{ t('notifications.pushHelp') }}</p>
          <p v-if="!panel.pushPublicKey" class="muted">{{ t('notifications.pushUnavailable') }}</p>
          <p v-else-if="!pushSupported" class="muted">{{ t('notifications.pushUnsupported') }}</p>
          <form v-else class="device-form" @submit.prevent="enablePush">
            <input v-model="deviceName" type="text" maxlength="80" :aria-label="t('notifications.deviceName')" :placeholder="t('notifications.deviceName')" :disabled="busy" />
            <el-button native-type="submit" :disabled="busy">{{ t('notifications.enableDevice') }}</el-button>
          </form>
          <p v-if="panel.devices.length && !settings.push" class="muted">{{ t('notifications.pushChannelOff') }}</p>
          <ul v-if="panel.devices.length" class="notification-list">
            <li v-for="device in panel.devices" :key="device.id">
              <div><strong>{{ device.label }}</strong><small v-if="currentDevice === device.id">{{ t('notifications.deviceActive') }}</small></div>
              <el-button text :disabled="busy" @click="removeDevice(device)">{{ t('notifications.removeDevice') }}</el-button>
            </li>
          </ul>
          <p v-else class="muted">{{ t('notifications.devicesEmpty') }}</p>
        </section>
      </div>

      <section class="panel">
        <h2>{{ t('notifications.bills') }}</h2>
        <p v-if="reminderSaved === 'bill'" class="success" role="status">{{ t('notifications.remindersSaved') }}</p>
        <ul v-if="panel.bills.length" class="notification-list">
          <li v-for="bill in panel.bills" :key="bill.id">
            <div><strong>{{ bill.name }}</strong><small>{{ bill.walletName }} · {{ ruleSummary(bill.rules) || t('notifications.noRules') }}</small></div>
            <el-button :disabled="busy" @click="openBill(bill)">{{ t('notifications.editBill') }}</el-button>
          </li>
        </ul>
        <p v-else class="muted">{{ t('notifications.billsEmpty') }}</p>
      </section>

      <section class="panel">
        <div class="section-title">
          <h2>{{ t('notifications.personal') }}</h2>
          <el-button type="primary" :disabled="busy" @click="openPersonal()">{{ t('notifications.addPersonal') }}</el-button>
        </div>
        <p v-if="reminderSaved === 'personal'" class="success" role="status">{{ t('notifications.remindersSaved') }}</p>
        <ul v-if="panel.reminders.length" class="notification-list">
          <li v-for="item in panel.reminders" :key="item.id">
            <div><strong>{{ item.name }}</strong><small>{{ formatWalletDay(item.dueOn) }} · {{ ruleSummary(item.rules) }}</small></div>
            <div class="reminder-actions">
              <el-button text :disabled="busy" @click="openPersonal(item)">{{ t('walletPlanning.edit') }}</el-button>
              <el-button text :disabled="busy" @click="removeReminder(item)">{{ t('finance.transactions.delete') }}</el-button>
            </div>
          </li>
        </ul>
        <p v-else class="muted">{{ t('notifications.personalEmpty') }}</p>
      </section>
    </template>
  </div>

  <AppDialog v-model="editorOpen" :icon="Bell" :busy="busy"
    :title="editingBill ? editingBill.name : t(editingReminder ? 'notifications.editPersonal' : 'notifications.addPersonal')"
    :description="t(editingBill ? 'notifications.editBillHelp' : showLeadTimes ? 'notifications.legacyPersonalHelp' : 'notifications.personalHelp')">
    <form class="app-dialog-form" @submit.prevent="saveReminder">
      <template v-if="!editingBill">
        <label>{{ t('notifications.name') }}<input v-model.trim="draft.name" maxlength="100" required :disabled="busy" /></label>
        <label>{{ t(showLeadTimes ? 'notifications.dueOn' : 'notifications.sendOn') }}<input v-model="draft.dueOn" type="date" :min="walletDateToday()" required :disabled="busy" /></label>
      </template>
      <p v-if="draft.rules.length === 0" class="muted">{{ t('notifications.noRules') }}</p>
      <fieldset v-for="(rule, index) in draft.rules" :key="rule.id" class="rule-fields" :disabled="busy">
        <div v-if="showLeadTimes" class="lead-fields">
          <label>
            {{ t('notifications.lead') }}
            <input v-model.number="rule.quantity" type="number" step="1" :min="rule.unit === 'months' ? 1 : 0"
              :max="rule.unit === 'months' ? maxMonths : 31" required />
          </label>
          <label>
            {{ t('notifications.leadUnit') }}
            <select :value="rule.unit" @change="changeUnit(rule, ($event.target as HTMLSelectElement).value as LeadUnit)">
              <option value="days">{{ t('notifications.leadDays') }}</option>
              <option value="months">{{ t('notifications.leadMonths') }}</option>
            </select>
          </label>
        </div>
        <div class="rule-actions">
          <label class="channel"><input v-model="rule.email" type="checkbox" /> {{ t('notifications.email') }}</label>
          <label class="channel"><input v-model="rule.push" type="checkbox" /> {{ t('notifications.push') }}</label>
          <el-button v-if="showLeadTimes" text type="danger" :aria-label="t('notifications.removeRule', { index: index + 1 })"
            :disabled="busy" @click="draft.rules.splice(index, 1)">{{ t('finance.transactions.delete') }}</el-button>
        </div>
      </fieldset>
      <el-button v-if="showLeadTimes" :disabled="busy || !leadToAdd" @click="addRule">{{ t('notifications.addRule') }}</el-button>
      <p v-if="editorError" class="notice" role="alert">{{ editorError }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="busy" @click="editorOpen = false">{{ t('finance.transactions.cancel') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="busy">{{ t('walletPlanning.save') }}</el-button>
      </div>
    </form>
  </AppDialog>
  <ActionConfirmationDialog v-if="confirmation" v-model="confirmationOpen" :action="confirmation" @confirm="confirmAction" />
</template>

<style scoped>
.notifications-page { display: grid; gap: 16px; }
.delivery-panels { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; }
.panel { padding: clamp(14px, 3vw, 22px); }
.panel h2 { margin: 0 0 14px; font-size: 1.15rem; }
.section-title, .notification-list li { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
.section-title h2 { margin: 0; }
.notification-list { padding: 0; margin: 8px 0 0; list-style: none; }
.notification-list li { border-top: 1px solid var(--color-border); padding: 12px 0; }
.notification-list li:last-child { padding-bottom: 0; }
.notification-list small { display: block; margin-top: 4px; color: var(--color-muted); overflow-wrap: anywhere; }
.delivery-settings { display: grid; justify-items: start; gap: 10px; }
.settings-feedback { min-height: 1.5em; }
.settings-feedback p { margin: 0; }
.device-heading { display: flex; align-items: center; gap: 4px; }
.device-heading h2 { margin: 0; }
.delivery-address { overflow-wrap: anywhere; }
.time-field { display: grid; gap: 4px; }
.device-form, .reminder-actions, .rule-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
.channel, .app-dialog-form .channel { display: inline-flex; align-items: center; gap: 6px; }
.channel input[type='checkbox'] { width: 16px; height: 16px; min-height: 0; padding: 0; margin: 0; }
.rule-fields { display: grid; gap: 8px; min-width: 0; margin: 0; padding: 10px; border: 1px solid var(--color-border); border-radius: 8px; }
.lead-fields { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 2fr); gap: 8px; }
.lead-fields :is(input, select) { width: 100%; }
.rule-actions .el-button { margin-left: auto; }
@media (max-width: 750px) { .delivery-panels { grid-template-columns: 1fr; } }
@media (max-width: 450px) { .notification-list li { flex-wrap: wrap; } }
</style>
