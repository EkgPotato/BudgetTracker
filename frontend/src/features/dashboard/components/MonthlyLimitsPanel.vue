<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ChartPie } from '@lucide/vue'
import 'dayjs/locale/pl'
import { api, ApiError, apiErrorMessage } from '@/shared/api/client'
import type { Category } from '@/shared/api/types'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import { formatMoney, t } from '@/shared/i18n/index'
import '@/shared/i18n/locales/walletPlanning'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import AppDialog from '@/shared/ui/AppDialog.vue'
import DescriptionTooltip from '@/shared/ui/DescriptionTooltip.vue'
import InfoTooltip from '@/shared/ui/InfoTooltip.vue'
import RowActions from '@/shared/ui/RowActions.vue'
import { walletPlanningApi, type CategoryLimit } from '@/features/wallet/api/planning'
import { formatWalletMonth, walletDateToday } from '@/features/wallet/lib/planningDate'

const props = defineProps<{ walletId: string }>()
const month = ref(walletDateToday().slice(0, 7))
const limits = ref<CategoryLimit[]>([])
const expenseCategories = ref<Category[]>([])
const loading = ref(false)
const busy = ref(false)
const loadError = ref('')
const actionError = ref('')
const status = ref('')
const editorOpen = ref(false)
const editorError = ref('')
const editing = ref<CategoryLimit | null>(null)
const categoryId = ref('')
const planned = ref<number | string>('')
const description = ref('')
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()
const monthLabel = computed(() => formatWalletMonth(month.value))
const unusedCategories = computed(() => {
  const used = new Set(limits.value.map(limit => limit.categoryId))
  return expenseCategories.value.filter(category => !used.has(category.id))
})
let loadVersion = 0

function categoryLabel(category: Category): string {
  const parent = expenseCategories.value.find(item => item.id === category.parentCategoryId)
  return parent ? `${parent.name} / ${category.name}` : category.name
}

function limitLabel(limit: CategoryLimit): string {
  const category = expenseCategories.value.find(item => item.id === limit.categoryId)
  return category ? categoryLabel(category) : limit.categoryName
}

async function load(): Promise<void> {
  const version = ++loadVersion
  const walletId = props.walletId
  const selectedMonth = month.value
  loading.value = true
  loadError.value = ''
  try {
    const [result, categories] = await Promise.all([
      walletPlanningApi.limits(walletId, selectedMonth),
      api.categories(walletId),
    ])
    if (version !== loadVersion) return
    limits.value = result
    expenseCategories.value = categories.filter(category => category.isActive && category.appliesTo === 'expense')
  } catch (failure) {
    if (version === loadVersion) loadError.value = apiErrorMessage(failure, t('categoryLimits.loadError'))
  } finally {
    if (version === loadVersion) loading.value = false
  }
}

watch([() => props.walletId, month], () => {
  limits.value = []
  expenseCategories.value = []
  status.value = ''
  actionError.value = ''
  void load()
}, { immediate: true })

function openEditor(limit?: CategoryLimit): void {
  editing.value = limit ?? null
  categoryId.value = limit?.categoryId ?? ''
  planned.value = limit?.planned ?? ''
  description.value = limit?.description ?? ''
  editorError.value = ''
  editorOpen.value = true
}

async function update(
  action: () => Promise<void>,
  successKey: string,
  failureMessage = actionError,
): Promise<void> {
  if (busy.value) return
  busy.value = true
  status.value = ''
  actionError.value = ''
  failureMessage.value = ''
  try {
    await action()
    editorOpen.value = false
    status.value = t(successKey)
    await load()
  } catch (failure) {
    if (failure instanceof ApiError && (failure.status === 409 || failure.status === 404)) {
      editorOpen.value = false
      actionError.value = t('walletPlanning.conflict')
      await load()
    } else {
      failureMessage.value = apiErrorMessage(failure, t('categoryLimits.saveError'))
    }
  } finally {
    busy.value = false
  }
}

function save(): void {
  const amount = Number(planned.value)
  if (!categoryId.value) {
    editorError.value = t('categoryLimits.selectCategory')
    return
  }
  if (!Number.isFinite(amount) || amount <= 0) {
    editorError.value = t('walletPlanning.amountInvalid')
    return
  }
  void update(
    () => walletPlanningApi.saveLimit(
      props.walletId, month.value, categoryId.value, amount, editing.value?.version, description.value.trim(),
    ),
    'categoryLimits.saved',
    editorError,
  )
}

function remove(limit: CategoryLimit): void {
  requestConfirmation({
    title: t('categoryLimits.deleteTitle'),
    description: t('categoryLimits.deleteHelp', { month: monthLabel.value }),
    subject: limitLabel(limit),
    confirmLabel: t('walletPlanning.remove'),
    run: () => update(() => walletPlanningApi.deleteLimit(props.walletId, month.value, limit), 'categoryLimits.deleted'),
  })
}
</script>

<template>
  <section class="panel limits-panel" aria-labelledby="monthly-limits-title">
    <div class="panel-title">
      <div class="limit-heading">
        <h2 id="monthly-limits-title">{{ t('categoryLimits.title') }}</h2>
        <InfoTooltip :label="t('categoryLimits.helpLabel')" :text="t('categoryLimits.help')" />
        <el-date-picker
          class="limit-month"
          v-model="month"
          type="month"
          value-format="YYYY-MM"
          format="MMMM YYYY"
          :aria-label="t('categoryLimits.month')"
          :clearable="false"
          :editable="false"
          :disabled="busy"
        />
      </div>
      <div class="limit-controls">
        <el-button :disabled="loading || busy || !!loadError" @click="update(() => walletPlanningApi.copyLimits(walletId, month), 'categoryLimits.copied')">
          {{ t('categoryLimits.copy') }}
        </el-button>
        <el-button type="primary" :disabled="loading || busy || !!loadError" @click="openEditor()">
          {{ t('categoryLimits.add') }}
        </el-button>
      </div>
    </div>

    <p v-if="status" class="success" role="status">{{ status }}</p>
    <p v-if="actionError" class="notice" role="alert">{{ actionError }}</p>
    <p v-if="loading" class="muted" role="status">{{ t('walletPlanning.loading') }}</p>
    <div v-else-if="loadError" class="notice" role="alert">
      {{ loadError }} <el-button @click="load">{{ t('walletPlanning.retry') }}</el-button>
    </div>
    <ul v-else-if="limits.length" class="limit-list">
      <li v-for="limit in limits" :key="limit.categoryId" class="limit-row">
        <div class="limit-category">
          <strong>{{ limitLabel(limit) }}</strong>
          <DescriptionTooltip :description="limit.description" />
        </div>
        <dl class="limit-amounts">
          <div><dt>{{ t('categoryLimits.plan') }}</dt><dd>{{ formatMoney(limit.planned) }}</dd></div>
          <div><dt>{{ t('categoryLimits.spent') }}</dt><dd>{{ formatMoney(limit.spent) }}</dd></div>
          <div><dt>{{ t('categoryLimits.remaining') }}</dt><dd :class="{ negative: limit.remaining < 0 }">{{ formatMoney(limit.remaining) }}</dd></div>
        </dl>
        <RowActions
          v-if="!busy"
          :row-name="limitLabel(limit)"
          :actions="[
            { label: t('walletPlanning.edit'), run: () => openEditor(limit) },
            { label: t('walletPlanning.remove'), run: () => remove(limit), danger: true },
          ]"
        />
      </li>
    </ul>
    <p v-else class="empty">{{ t('categoryLimits.empty') }}</p>
  </section>

  <AppDialog
    v-model="editorOpen"
    :title="t(editing ? 'categoryLimits.editTitle' : 'categoryLimits.addTitle')"
    :description="t('categoryLimits.editHelp', { month: monthLabel })"
    :icon="ChartPie"
    :busy="busy"
  >
    <form class="app-dialog-form" novalidate @submit.prevent="save">
      <label v-if="!editing">
        {{ t('walletPlanning.category') }}
        <el-select v-model="categoryId" filterable :disabled="!unusedCategories.length">
          <el-option v-for="category in unusedCategories" :key="category.id" :label="categoryLabel(category)" :value="category.id" />
        </el-select>
      </label>
      <strong v-else>{{ limitLabel(editing) }}</strong>
      <p v-if="!editing && !unusedCategories.length" class="notice">{{ t('categoryLimits.allUsed') }}</p>
      <label>
        {{ t('walletPlanning.amount') }}
        <el-input v-model="planned" type="number" inputmode="decimal" min="0.01" step="0.01" required />
      </label>
      <label>
        {{ t('categoryLimits.description') }}
        <el-input v-model="description" type="textarea" :maxlength="500" :rows="2" />
      </label>
      <p v-if="editorError" class="notice" role="alert">{{ editorError }}</p>
      <div class="app-dialog-actions">
        <el-button :disabled="busy" @click="editorOpen = false">{{ t('walletPlanning.close') }}</el-button>
        <el-button type="primary" native-type="submit" :loading="busy" :disabled="!editing && !unusedCategories.length">
          {{ t('walletPlanning.save') }}
        </el-button>
      </div>
    </form>
  </AppDialog>

  <ActionConfirmationDialog v-if="confirmation" v-model="confirmationOpen" :action="confirmation" @confirm="confirmAction" />
</template>

<style scoped>
.limits-panel {
  margin-bottom: 18px;
}

.limits-panel .panel-title, .limit-controls, .limit-heading {
  flex-wrap: wrap;
}

.limits-panel .panel-title {
  margin-bottom: 4px;
}

.limits-panel h2 {
  margin: 0;
}

.limit-controls, .limit-heading {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
  max-width: 100%;
}

.limit-heading .limit-month {
  width: min(172px, 100%);
  min-width: 0;
}

.limit-controls > .el-button {
  margin: 0;
  height: auto;
  min-height: 32px;
  max-width: 100%;
  white-space: normal;
}

.limit-list {
  list-style: none;
  padding: 0;
  margin: 0;
}

.limit-row {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 2fr) auto;
  gap: 12px;
  align-items: center;
  padding-block: 8px;
  border-bottom: 1px solid var(--color-border);
}

.limit-row:last-child {
  border-bottom: none;
}

.limit-category {
  overflow-wrap: anywhere;
}

.limit-amounts {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 8px;
  margin: 0;
}

.limit-amounts dt {
  color: var(--color-muted);
  font-size: 12px;
}

.limit-amounts dd {
  margin: 4px 0 0;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
  overflow-wrap: anywhere;
}

@media (max-width: 679.98px) {
  .limit-row {
    grid-template-columns: minmax(0, 1fr) auto;
  }

  .limit-amounts {
    grid-row: 2;
    grid-column: 1 / -1;
  }
}
</style>
