import { request } from '@/shared/api/client'

export interface CategoryLimit {
  categoryId: string
  categoryName: string
  planned: number
  spent: number
  remaining: number
  version: string
  description?: string | null
}

export type BillFrequency = 'weekly' | 'monthly' | 'yearly'

export interface BillScheduleInput {
  name: string
  amount: number
  accountId: string
  categoryId: string
  firstDueOn: string
  frequency: BillFrequency
}

export interface BillSchedule extends BillScheduleInput {
  id: string
  version: string
}

export interface BillOccurrence {
  billId: string
  dueOn: string
  name: string
  amount: number
  accountId: string
  categoryId: string
  version: string
  canPay: boolean
}

export interface RecurringBills {
  rules: BillSchedule[]
  occurrences: BillOccurrence[]
}

type ResolveBill = { version: string } & (
  | { status: 'paid'; amount: number; occurredOn: string }
  | { status: 'skipped' }
)

function limitsPath(walletId: string): string {
  return `/budget-spaces/${encodeURIComponent(walletId)}/category-limits`
}

function billsPath(walletId: string): string {
  return `/budget-spaces/${encodeURIComponent(walletId)}/recurring-bills`
}

export const walletPlanningApi = {
  limits(walletId: string, month: string) {
    return request<CategoryLimit[]>(`${limitsPath(walletId)}?month=${encodeURIComponent(month)}`, {}, walletId)
  },
  saveLimit(walletId: string, month: string, categoryId: string, planned: number, version?: string, description?: string) {
    return request<void>(`${limitsPath(walletId)}/${encodeURIComponent(categoryId)}?month=${encodeURIComponent(month)}`, {
      method: 'PUT',
      body: JSON.stringify({ planned, version, description }),
    })
  },
  deleteLimit(walletId: string, month: string, item: CategoryLimit) {
    const query = new URLSearchParams({ month, version: item.version })
    return request<void>(`${limitsPath(walletId)}/${encodeURIComponent(item.categoryId)}?${query}`, { method: 'DELETE' })
  },
  copyLimits(walletId: string, month: string) {
    return request<void>(`${limitsPath(walletId)}/copy-from-previous?month=${encodeURIComponent(month)}`, { method: 'POST' })
  },
  recurringBills(walletId: string) {
    return request<RecurringBills>(billsPath(walletId), {}, walletId)
  },
  saveBill(walletId: string, input: BillScheduleInput, rule?: BillSchedule) {
    const path = billsPath(walletId)
    if (!rule) return request<void>(path, { method: 'POST', body: JSON.stringify(input) })
    return request<void>(`${path}/${encodeURIComponent(rule.id)}`, {
      method: 'PUT',
      body: JSON.stringify({ ...input, version: rule.version }),
    })
  },
  endBill(walletId: string, rule: BillSchedule) {
    return request<void>(`${billsPath(walletId)}/${encodeURIComponent(rule.id)}?version=${encodeURIComponent(rule.version)}`, { method: 'DELETE' })
  },
  resolveBill(walletId: string, occurrence: BillOccurrence, resolution: ResolveBill) {
    const path = `${billsPath(walletId)}/${encodeURIComponent(occurrence.billId)}/occurrences/${encodeURIComponent(occurrence.dueOn)}`
    return request<void>(path, { method: 'PUT', body: JSON.stringify(resolution) })
  },
}
