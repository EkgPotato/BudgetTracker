import { computed, ref, type ComputedRef, type Ref } from 'vue'
import { api, type TransactionSort } from '@/shared/api/client'
import { dateRangeForPreset, type DateRangePreset } from '@/shared/lib/dateRange'
import { t } from '@/shared/i18n/index'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import { toCents } from '@/shared/lib/money'
import type { Account, Category, Transaction, OperationKind } from '@/shared/api/types'

export interface TransactionFilters {
  kinds: OperationKind[]
  accountIds: string[]
  categoryIds: string[]
  from: string
  to: string
}

export interface TransactionCategoryTotal {
  name: string
  cents: number
}

interface UseTransactionsReturn {
  items: Ref<Transaction[]>
  accounts: Ref<Account[]>
  categories: Ref<Category[]>
  filters: Ref<TransactionFilters>
  datePreset: Ref<DateRangePreset>
  sort: Ref<TransactionSort | null>
  filteredItems: ComputedRef<Transaction[]>
  incomeCents: ComputedRef<number>
  expenseCents: ComputedRef<number>
  balanceCents: ComputedRef<number>
  categoryBreakdown: ComputedRef<TransactionCategoryTotal[]>
  maxCategoryCents: ComputedRef<number>
  total: Ref<number>
  page: Ref<number>
  pageSize: number
  load: () => Promise<void>
  loadPage: () => Promise<void>
  applyPreset: () => void
  resetFilters: () => void
}

const emptyFilters = (): TransactionFilters => ({ kinds: [], accountIds: [], categoryIds: [], from: '', to: '' })

export function useTransactions(): UseTransactionsReturn {
  const { activeId } = storeToRefs(useBudgetSpace())
  const items = ref<Transaction[]>([])
  const accounts = ref<Account[]>([])
  const categories = ref<Category[]>([])
  const filters = ref<TransactionFilters>(emptyFilters())
  const datePreset = ref<DateRangePreset>('month')
  const sort = ref<TransactionSort | null>(null)
  const total = ref(0)
  const page = ref(1)
  const pageSize = 25
  let requestVersion = 0

  const selectedCategories = computed(() => {
    const selected = new Set(filters.value.categoryIds)
    let changed = true
    while (changed) {
      changed = false
      for (const category of categories.value) {
        if (category.parentCategoryId && selected.has(category.parentCategoryId) && !selected.has(category.id)) {
          selected.add(category.id)
          changed = true
        }
      }
    }
    return selected
  })

  const filteredItems = computed(() => items.value.filter(transaction =>
    (!filters.value.kinds.length || filters.value.kinds.includes(transaction.kind)) &&
    (!filters.value.accountIds.length || filters.value.accountIds.includes(transaction.accountId)) &&
    (!filters.value.categoryIds.length || (transaction.categoryId != null && selectedCategories.value.has(transaction.categoryId))) &&
    (!filters.value.from || transaction.occurredOn >= filters.value.from) &&
    (!filters.value.to || transaction.occurredOn <= filters.value.to)))

  const incomeCents = computed(() => filteredItems.value
    .filter(item => item.kind === 'income')
    .reduce((total, item) => total + toCents(item.amount), 0))
  const expenseCents = computed(() => filteredItems.value
    .filter(item => item.kind === 'expense')
    .reduce((total, item) => total + toCents(item.amount), 0))
  const balanceCents = computed(() => incomeCents.value - expenseCents.value)
  const categoryBreakdown = computed(() => {
    const totals = new Map<string, TransactionCategoryTotal>()
    for (const item of filteredItems.value.filter(entry => entry.kind === 'expense')) {
      const key = item.categoryId ?? 'other'
      const current = totals.get(key) ?? { name: item.categoryName || t('finance.transactions.noCategory'), cents: 0 }
      current.cents += toCents(item.amount)
      totals.set(key, current)
    }
    return [...totals.values()].sort((left, right) => right.cents - left.cents).slice(0, 4)
  })
  const maxCategoryCents = computed(() => Math.max(...categoryBreakdown.value.map(item => item.cents), 1))

  async function load(): Promise<void> {
    const id = activeId.value
    if (!id) return
    const [loadedAccounts, loadedCategories] = await Promise.all([api.accounts(id), api.categories(id)])
    if (id !== activeId.value) return
    accounts.value = loadedAccounts
    categories.value = loadedCategories
    await loadPage()
  }

  async function loadPage(): Promise<void> {
    const version = ++requestVersion
    const id = activeId.value
    if (!id) return
    const result = await api.transactionPage({
      offset: (page.value - 1) * pageSize, limit: pageSize, budgetSpaceId: id,
      from: filters.value.from, to: filters.value.to,
      kinds: filters.value.kinds, accountIds: filters.value.accountIds,
      categoryIds: [...selectedCategories.value],
      ...sort.value,
    })
    if (version !== requestVersion || id !== activeId.value) return
    items.value = result.items
    total.value = result.total
  }

  function applyPreset(): void {
    if (datePreset.value === 'custom') return
    Object.assign(filters.value, dateRangeForPreset(datePreset.value))
  }

  function resetFilters(): void {
    filters.value = emptyFilters()
    datePreset.value = 'custom'
  }

  return {
    items,
    accounts,
    categories,
    filters,
    datePreset,
    sort,
    filteredItems,
    incomeCents,
    expenseCents,
    balanceCents,
    categoryBreakdown,
    maxCategoryCents,
    total,
    page,
    pageSize,
    load,
    loadPage,
    applyPreset,
    resetFilters,
  }
}
