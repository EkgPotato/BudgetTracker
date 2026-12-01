<script setup lang="ts">
import { formatCents } from '@/shared/lib/money'
import { t } from '@/shared/i18n/index'
import type { TransactionCategoryTotal } from '../composables/useTransactions'
import type { Transaction } from '@/shared/api/types'

defineProps<{
  items: Transaction[]
  incomeCents: number
  expenseCents: number
  balanceCents: number
  categoryBreakdown: TransactionCategoryTotal[]
  maxCategoryCents: number
  categories: { id: string; name: string }[]
}>()
</script>

<template>
  <section class="transaction-summary" :aria-label="t('finance.transactions.summaryLabel')">
    <article><span>{{ t('finance.transactions.income') }}</span><strong class="income">{{ formatCents(incomeCents) }}</strong><small>{{ t('finance.transactions.selectedFilters') }}</small></article>
    <article><span>{{ t('finance.transactions.expense') }}</span><strong class="expense">{{ formatCents(expenseCents) }}</strong><small>{{ t('finance.transactions.selectedFilters') }}</small></article>
    <article><span>{{ t('finance.reports.balance') }}</span><strong :class="balanceCents >= 0 ? 'income' : 'expense'">{{ formatCents(balanceCents) }}</strong><small>{{ t('finance.transactions.count', { count: items.length }) }}</small></article>
  </section>
  <section class="analytics-grid">
    <article class="panel category-chart"><div class="panel-head"><div><p class="section-kicker">{{ t('finance.transactions.analyticsKicker') }}</p><h3>{{ t('finance.transactions.largestExpenseCategories') }}</h3></div><span class="chart-icon">◔</span></div><div v-if="categoryBreakdown.length" class="category-bars"><div v-for="entry in categoryBreakdown" :key="entry.name" class="bar-row"><div class="bar-label"><span>{{ entry.name }}</span><strong>{{ formatCents(entry.cents) }}</strong></div><div class="bar-track"><i :style="{ width: `${(entry.cents / maxCategoryCents) * 100}%` }"></i></div></div></div><p v-else class="empty">{{ t('finance.transactions.noExpenses') }}</p></article>
    <article class="panel category-guide"><p class="section-kicker">{{ t('finance.transactions.contextKicker') }}</p><h3>{{ t('finance.transactions.categoriesInFilter') }}</h3><p>{{ t('finance.transactions.categoriesHint') }}</p><div class="category-chips"><span v-for="category in categories.slice(0, 6)" :key="category.id">{{ category.name }}</span></div></article>
  </section>
</template>

<style scoped>
.transaction-summary {
  display: grid;
  grid-template-columns: repeat(3,1fr);
  gap: 16px;
}

.transaction-summary article {
  padding: 19px 20px;
  border: 1px solid var(--color-border);
  border-radius: 16px;
  background: var(--color-surface);
  box-shadow: var(--shadow-panel);
}

.transaction-summary span, .transaction-summary small {
  display: block;
  color: var(--color-muted);
  font-size: 12px;
}

.transaction-summary strong {
  display: block;
  margin: 9px 0 4px;
  font-size: 25px;
  font-variant-numeric: tabular-nums;
}

.income {
  color: var(--color-income);
}

.expense {
  color: var(--color-expense);
}

.analytics-grid {
  display: grid;
  grid-template-columns: 1.4fr .8fr;
  gap: 18px;
}

.panel {
  padding: 22px;
  border-radius: 18px;
}

.panel-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
}

.section-kicker {
  margin: 0 0 6px;
  color: var(--color-link);
  font-size: 11px;
  font-weight: 800;
  letter-spacing: .12em;
}

.panel h3 {
  margin: 0;
  color: var(--color-text);
}

.chart-icon {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  border-radius: 12px;
  background: var(--color-selected);
  color: var(--color-on-selected);
  font-size: 20px;
}

.category-bars {
  display: grid;
  gap: 15px;
  margin-top: 23px;
}

.bar-label {
  display: flex;
  justify-content: space-between;
  gap: 12px;
  font-size: 13px;
}

.bar-label span {
  font-weight: 700;
}

.bar-label strong {
  color: var(--color-muted);
  font-variant-numeric: tabular-nums;
}

.bar-track {
  height: 9px;
  margin-top: 7px;
  overflow: hidden;
  border-radius: 99px;
  background: var(--color-chart-track);
}

.bar-track i {
  display: block;
  height: 100%;
  border-radius: inherit;
  background: var(--color-chart);
}

.category-guide {
  background: var(--color-sidebar);
  color: var(--color-sidebar-text);
}

.category-guide h3 {
  color: var(--color-sidebar-text);
}

.category-guide>p:not(.section-kicker) {
  color: var(--color-sidebar-muted);
  line-height: 1.55;
}

.category-guide .section-kicker {
  color: var(--color-sidebar-accent);
}

.category-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 22px;
}

.category-chips span {
  padding: 6px 9px;
  border: 1px solid var(--color-sidebar-border);
  border-radius: 99px;
  color: var(--color-sidebar-text);
  font-size: 11px;
}

@media(max-width:800px) {
  .transaction-summary, .analytics-grid {
    grid-template-columns: 1fr;
  }

  .transaction-summary article, .panel {
    padding: 18px;
  }

  .transaction-summary strong {
    font-size: 22px;
  }
}
</style>
