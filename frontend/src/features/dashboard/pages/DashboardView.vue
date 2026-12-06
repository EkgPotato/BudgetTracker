<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { api } from '@/shared/api/client'
import { formatMoney, t } from '@/shared/i18n/index'
import { accountTypeLabel, type Dashboard } from '@/shared/api/types'
import { dateRangeForPreset } from '@/shared/lib/dateRange'
import { toCents } from '@/shared/lib/money'
import type { DateRangeReport } from '@/shared/api/types'
import '@/shared/i18n/locales/operationMessages'
import { operationClass, operationIcon, operationLabel, operationSign } from '@/shared/lib/operations'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import MonthlyLimitsPanel from '../components/MonthlyLimitsPanel.vue'
import DescriptionTooltip from '@/shared/ui/DescriptionTooltip.vue'
const data = ref<Dashboard>(); const error = ref('')
const report = ref<DateRangeReport>()
const categoryBreakdown = computed(() => (report.value?.categories ?? [])
  .filter(category => category.kind === 'expense')
  .map(category => ({ name: category.category || t('finance.transactions.noCategory'), cents: toCents(category.total) }))
  .sort((a, b) => b.cents - a.cents).slice(0, 4))
const maxCategoryCents = computed(() => Math.max(1, ...categoryBreakdown.value.map(item => item.cents)))
const analytics = { categoryBreakdown, maxCategoryCents }
const analyticsError = ref(false)
const analyticsLoading = ref(false)
const { activeId } = storeToRefs(useBudgetSpace())
let requestVersion = 0
async function loadAnalytics(budgetSpaceId: string, version: number): Promise<void> {
  analyticsError.value = false
  analyticsLoading.value = true
  try {
    const range = dateRangeForPreset('month')
    const result = await api.reportRange(range.from, range.to, budgetSpaceId)
    if (version === requestVersion) report.value = result
  } catch { if (version === requestVersion) analyticsError.value = true }
  finally { if (version === requestVersion) analyticsLoading.value = false }
}
async function load(): Promise<void> {
  const version = ++requestVersion
  const budgetSpaceId = activeId.value
  if (!budgetSpaceId) return
  error.value = ''
  try {
    const result = await api.dashboard(budgetSpaceId)
    if (version !== requestVersion) return
    data.value = result
  } catch { if (version === requestVersion) error.value = t('finance.dashboard.loadError'); return }
  await loadAnalytics(budgetSpaceId, version)
}
onMounted(() => { void load() })
</script>
<template><div v-if="error" class="notice">{{ error }}</div><template v-else>
  <section class="stats" v-if="data"><article><span>{{ t('finance.dashboard.totalBalance') }}</span><strong>{{ formatMoney(data.totalBalance) }}</strong><small>{{ t('finance.dashboard.activeAccounts') }}</small></article><article><span>{{ t('finance.dashboard.monthlyIncome') }}</span><strong class="positive">{{ formatMoney(data.incomeThisMonth) }}</strong><small>{{ t('finance.dashboard.actualIncome') }}</small></article><article><span>{{ t('finance.dashboard.monthlyExpenses') }}</span><strong class="negative">{{ formatMoney(data.expenseThisMonth) }}</strong><small>{{ t('finance.dashboard.actualExpenses') }}</small></article></section>
  <MonthlyLimitsPanel v-if="activeId" :key="activeId" :wallet-id="activeId" />
  <section class="panel overview-chart" v-if="data"><h2>{{ t('finance.transactions.largestExpenseCategories') }}</h2><p class="muted">{{ t('finance.dashboard.monthlyExpenses') }}</p><p v-if="analyticsLoading" class="muted" role="status">{{ t('operations.analyticsLoading') }}</p><div v-else-if="analyticsError" class="notice" role="alert">{{ t('operations.analyticsFailed') }} <el-button @click="loadAnalytics">{{ t('operations.retry') }}</el-button></div><div v-else-if="analytics.categoryBreakdown.value.length" class="chart-scroll"><div class="chart-columns" role="list" :aria-label="t('finance.transactions.largestExpenseCategories')"><div v-for="entry in analytics.categoryBreakdown.value" :key="entry.name" class="chart-column" role="listitem"><strong>{{ formatMoney(entry.cents / 100) }}</strong><div class="chart-column-area"><span :style="{ height: `${entry.cents / analytics.maxCategoryCents.value * 100}%` }"></span></div><span class="chart-label">{{ entry.name }}</span></div></div></div><p v-else class="empty">{{ t('finance.transactions.noExpenses') }}</p></section>
  <section v-if="data" class="grid two">
    <article class="panel"><div class="panel-title"><h2>{{ t('finance.dashboard.yourAccounts') }}</h2><RouterLink to="/accounts">{{ t('finance.dashboard.viewAll') }}</RouterLink></div><div class="account-row" v-for="account in data.accounts" :key="account.id"><span class="account-icon">▣</span><span>{{ account.name }}<small>{{ accountTypeLabel(account.type) }}</small></span><strong>{{ formatMoney(account.balance) }}</strong></div></article>
    <article class="panel">
      <div class="panel-title"><h2>{{ t('finance.dashboard.recentTransactions') }}</h2><RouterLink to="/transactions">{{ t('finance.dashboard.fullHistory') }}</RouterLink></div>
      <div v-for="transaction in data.recentTransactions" :key="transaction.id" class="transaction-row">
        <span class="round-icon" :class="operationClass(transaction.kind)" aria-hidden="true">{{ operationIcon(transaction.kind) }}</span>
        <span>
          {{ transaction.categoryName || operationLabel(transaction.kind) }}
          <DescriptionTooltip :description="transaction.description" />
          <small>{{ operationLabel(transaction.kind) }} · {{ transaction.accountName }} · {{ transaction.occurredOn }}</small>
        </span>
        <strong :class="operationClass(transaction.kind)">{{ operationSign(transaction.kind) }}{{ formatMoney(transaction.amount) }}</strong>
      </div>
    </article>
  </section>
  <div v-else class="loading">{{ t('finance.dashboard.loading') }}</div>
</template></template>
<style scoped>
.overview-chart {
  margin-bottom: 18px;
}

.chart-scroll {
  overflow-x: auto;
}

.chart-columns {
  display: flex;
  gap: clamp(16px,4vw,48px);
  align-items: end;
  min-width: 320px;
  padding: 12px 12px 4px;
}

.chart-column {
  flex: 1;
  min-width: 70px;
  max-width: 160px;
  display: grid;
  text-align: center;
  gap: 8px;
  font-size: 12px;
}

.chart-column strong {
  font-size: 12px;
  white-space: nowrap;
  font-variant-numeric: tabular-nums;
}

.chart-column-area {
  position: relative;
  display: flex;
  align-items: end;
  justify-content: center;
  height: 170px;
  border-bottom: 1px solid var(--color-border);
}

.chart-column-area::before, .chart-column-area span {
  width: min(58px, 70%);
  border-radius: 5px 5px 0 0;
}

.chart-column-area::before {
  position: absolute;
  inset: 0 auto;
  background: var(--color-chart-track);
  content: '';
}

.chart-column-area span {
  position: relative;
  min-height: 3px;
  background: var(--color-chart);
}

.chart-label {
  overflow-wrap: anywhere;
  color: var(--el-text-color-regular);
  font-weight: 600;
}
</style>
