import { t } from '@/shared/i18n/index'
import type { OperationKind } from '@/shared/api/types'
import '@/shared/i18n/locales/operationMessages'

export function isDebit(kind: OperationKind): boolean {
  return kind === 'expense' || kind === 'transferDebit'
}

const operationClasses = {
  income: 'operation-income',
  expense: 'operation-expense',
  transferDebit: 'operation-transfer',
  transferCredit: 'operation-transfer',
  openingBalance: 'operation-opening',
} as const satisfies Record<OperationKind, string>

export function operationClass(kind: OperationKind): string {
  return operationClasses[kind]
}

export function operationSign(kind: OperationKind): string {
  return kind === 'openingBalance' ? '' : isDebit(kind) ? '−' : '+'
}

export function operationIcon(kind: OperationKind): string {
  if (kind === 'transferDebit' || kind === 'transferCredit') return '↔'
  return operationSign(kind) || '='
}

export function operationLabel(kind: OperationKind): string {
  if (kind === 'transferDebit' || kind === 'transferCredit' || kind === 'openingBalance') return t(`operations.${kind}`)
  return t(`finance.transactions.${kind}`)
}
