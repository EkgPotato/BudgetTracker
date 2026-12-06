import { t } from '@/shared/i18n/index'

export type TransactionKind = 'income' | 'expense'
export type OperationKind = TransactionKind | 'openingBalance' | 'transferDebit' | 'transferCredit'
export type AccountType = 'bank' | 'savings'

export function accountTypeLabel(type: AccountType): string {
  return t(`finance.accountTypes.${type}`)
}
export type BudgetSpaceRole = 'owner' | 'editor'
export interface BudgetSpace { id: string; name: string; isActive: boolean; role: BudgetSpaceRole; isShared: boolean }
export interface BudgetSpaceMember { userId: string; displayName: string; role: BudgetSpaceRole }
export interface BudgetSpaceInvitation { id: string; email: string; role: BudgetSpaceRole; expiresAtUtc: string }
export interface ReceivedBudgetSpaceInvitation {
  id: string
  budgetSpaceName: string
  role: BudgetSpaceRole
  expiresAtUtc: string
}
export interface BudgetSpaceSharing { members: BudgetSpaceMember[]; invitations: BudgetSpaceInvitation[] }
export interface TransferAccount { id: string; name: string; budgetSpaceId: string; budgetSpaceName: string }
export interface Account { id: string; budgetSpaceId: string; budgetSpaceName?: string; name: string; description?: string | null; type: AccountType; currency: string; balance: number; isActive: boolean }
export interface Category { id: string; budgetSpaceId: string; name: string; description?: string | null; appliesTo: TransactionKind; parentCategoryId?: string | null; isActive: boolean; sortOrder: number }
export interface Transaction { id: string; accountId: string; categoryId?: string | null; kind: OperationKind; amount: number; occurredOn: string; description?: string; accountName?: string; categoryName?: string; parentCategoryName?: string; version: string; canDuplicateTransfer?: boolean }
export interface ReportCategory { kind: TransactionKind; categoryId: string; category: string; total: number; count: number }
export interface MonthlyReport { year: number; month: number; income: number; expenses: number; categories: ReportCategory[] }
export interface DateRangeReport { from: string; to: string; income: number; expenses: number; categories: ReportCategory[] }
export interface Dashboard { totalBalance: number; incomeThisMonth: number; expenseThisMonth: number; accounts: Account[]; recentTransactions: Transaction[] }
