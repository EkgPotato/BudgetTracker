import { locale, t } from '@/shared/i18n/index'
import { useSessionStore, type AuthUser } from '@/shared/stores/session'
import type { Account, AccountType, BudgetSpace, BudgetSpaceRole, BudgetSpaceSharing, Category, Dashboard, DateRangeReport, MonthlyReport, OperationKind, ReceivedBudgetSpaceInvitation, Transaction, TransactionKind, TransferAccount } from './types'
import '@/shared/i18n/locales/sessionRecovery'

const apiBaseUrl = '/api'
export interface CreateAccountRequest { budgetSpaceId: string; name: string; description?: string; type: AccountType; openingBalance: number; openingBalanceDate?: string }
export interface CreateCategoryRequest { budgetSpaceId: string; name: string; description?: string; appliesTo: TransactionKind; parentCategoryId: string | null; sortOrder: number }
export interface CreateTransactionRequest { accountId: string; categoryId: string; kind: TransactionKind; amount: number; occurredOn: string; description: string }
export interface CreateTransferRequest { sourceAccountId: string; destinationAccountId: string; amount: number; occurredOn: string; description: string; shareNote: boolean }
export type TransferCopy = Omit<CreateTransferRequest, 'occurredOn' | 'description'> & { description: string | null }
export interface CompleteOnboardingRequest { displayName: string; budgetSpaceName: string; accountName: string; accountType: AccountType; openingBalance: number }
export interface ChangeEmailRequest { newEmail: string; currentPassword: string }
export interface ChangePasswordRequest { currentPassword: string; newPassword: string }
export interface TransactionSort {
  sortBy: 'kind' | 'category' | 'subcategory' | 'account' | 'date' | 'amount'
  sortDirection: 'descending' | 'ascending'
}
export interface TransactionPageRequest extends Partial<TransactionSort> { offset: number; limit: number; budgetSpaceId?: string; from?: string; to?: string; kinds?: OperationKind[]; accountIds?: string[]; categoryIds?: string[] }
export interface TransactionPage { items: Transaction[]; total: number; offset: number; limit: number }

function transactionPageQuery(filters: TransactionPageRequest): string {
  const query = new URLSearchParams({ offset: String(filters.offset), limit: String(filters.limit) })
  if (filters.budgetSpaceId) query.set('budgetSpaceId', filters.budgetSpaceId)
  if (filters.from) query.set('from', filters.from)
  if (filters.to) query.set('to', filters.to)
  if (filters.sortBy && filters.sortDirection) {
    query.set('sortBy', filters.sortBy)
    query.set('sortDirection', filters.sortDirection)
  }
  for (const kind of filters.kinds ?? []) query.append('kinds', kind)
  for (const id of filters.accountIds ?? []) query.append('accountIds', id)
  for (const id of filters.categoryIds ?? []) query.append('categoryIds', id)
  return query.toString()
}

const sessionExpiredListeners = new Set<() => void>()
const walletAccessListeners = new Set<(id: string) => void>()

export function onSessionExpired(listener: () => void): () => void {
  sessionExpiredListeners.add(listener)
  return () => sessionExpiredListeners.delete(listener)
}

export function onWalletAccessLost(listener: (id: string) => void): () => void {
  walletAccessListeners.add(listener)
  return () => walletAccessListeners.delete(listener)
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    message: string,
    public readonly validationErrors: Record<string, string[]> = {},
    public readonly code?: string,
  ) { super(message); this.name = 'ApiError' }
}

async function responseError(response: Response): Promise<ApiError> {
  const body = await response.text()
  if (!body) return new ApiError(response.status, t('auth.operationFailed'))
  try {
    const problem: unknown = JSON.parse(body)
    if (typeof problem === 'object' && problem !== null) {
      const data = problem as Record<string, unknown>
      const code = typeof data.code === 'string' ? data.code : undefined
      if (typeof data.errors === 'object' && data.errors !== null) {
        const errors = Object.fromEntries(Object.entries(data.errors).map(([field, value]) => [
          field, Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [],
        ]))
        const messages = Object.values(errors).flat()
        if (messages.length) return new ApiError(response.status, messages.join(' '), errors, code)
      }
      for (const message of [data.message, data.detail, data.title]) {
        if (typeof message === 'string') return new ApiError(response.status, message, {}, code)
      }
    }
  } catch { /* plain text is a supported fallback */ }
  return new ApiError(response.status, body)
}

let csrf: { session: ReturnType<typeof useSessionStore>; revision: string | null; token: Promise<string> } | undefined

function csrfToken(session: ReturnType<typeof useSessionStore>, revision: string | null): Promise<string> {
  if (csrf?.session === session && csrf.revision === revision) return csrf.token
  const token = fetch(`${apiBaseUrl}/auth/csrf`, { headers: { 'Accept-Language': locale.value }, cache: 'no-store' })
    .then(async response => {
      if (!response.ok) throw await responseError(response)
      const { requestToken } = await response.json() as { requestToken: string }
      return requestToken
    })
    .finally(() => {
      if (csrf?.token === token) csrf = undefined
    })
  csrf = { session, revision, token }
  return token
}

export async function request<T>(path: string, init: RequestInit = {}, walletId?: string): Promise<T> {
  const session = useSessionStore()
  const headers = new Headers(init.headers)
  if (!(init.body instanceof FormData)) headers.set('Content-Type', 'application/json')
  headers.set('Accept-Language', locale.value)
  const revision = session.revision()
  const signedIn = Boolean(session.user)
  if (init.method && init.method !== 'GET' && init.method !== 'HEAD') {
    if (!session.isCurrent()) {
      await restoreSession(true)
      throw new ApiError(409, t('auth.sessionChanged'))
    }
    headers.set('X-CSRF-TOKEN', await csrfToken(session, revision))
    if (session.revision() !== revision) throw new ApiError(409, t('auth.sessionChanged'))
  }
  const response = await fetch(`${apiBaseUrl}${path}`, { ...init, headers })
  if (!response.ok) {
    if (response.status === 404 && walletId && signedIn && session.revision() === revision)
      walletAccessListeners.forEach(listener => listener(walletId))
    if (response.status === 401 && signedIn && session.revision() === revision && path !== '/auth/login') {
      session.publish(null)
      sessionExpiredListeners.forEach(listener => listener())
    }
    if (response.status === 401 && path === '/auth/login')
      throw new ApiError(response.status, t('auth.invalidCredentials'))
    throw await responseError(response)
  }
  if (response.status === 204) return undefined as T
  if (response.status === 202) {
    const body = await response.text()
    return body ? JSON.parse(body) as T : undefined as T
  }
  return response.json() as Promise<T>
}

let restoration: { session: ReturnType<typeof useSessionStore>; revision: string | null; pending: Promise<void> } | undefined

export function restoreSession(force = false): Promise<void> {
  const session = useSessionStore()
  const revision = session.revision()
  if (restoration?.session === session && restoration.revision === revision) return restoration.pending
  if (!force && session.initialized && session.isCurrent()) return Promise.resolve()

  const pending = api.me().then(user => {
    if (session.revision() === revision) session.hydrate(user)
  }).catch((error: unknown) => {
    if (error instanceof ApiError && error.status === 401 && session.revision() === revision) session.hydrate(null)
  }).finally(() => {
    if (restoration?.pending === pending) restoration = undefined
  })
  restoration = { session, revision, pending }
  return pending
}

function walletQuery(id?: string): string {
  return id ? `budgetSpaceId=${encodeURIComponent(id)}` : ''
}

function walletRead<T>(path: string, id?: string): Promise<T> {
  return request<T>(id ? `${path}${path.includes('?') ? '&' : '?'}${walletQuery(id)}` : path, {}, id)
}

function sharingPath(id: string): string { return `/budget-spaces/${encodeURIComponent(id)}` }

export const api = {
  dashboard: (budgetSpaceId?: string) => walletRead<Dashboard>('/dashboard', budgetSpaceId),
  spaces: () => request<BudgetSpace[]>('/budget-spaces'),
  accounts: (budgetSpaceId?: string) => walletRead<Account[]>('/accounts', budgetSpaceId),
  categories: (budgetSpaceId?: string) => walletRead<Category[]>('/categories', budgetSpaceId),
  transactions: (budgetSpaceId?: string) => walletRead<Transaction[]>('/transactions', budgetSpaceId),
  transactionPage: (filters: TransactionPageRequest) => request<TransactionPage>(`/transactions/page?${transactionPageQuery(filters)}`, {}, filters.budgetSpaceId),
  createSpace: (name: string) => request<BudgetSpace>('/budget-spaces', { method: 'POST', body: JSON.stringify({ name }) }),
  sharing: (id: string) => request<BudgetSpaceSharing>(`${sharingPath(id)}/sharing`, {}, id),
  invite: (id: string, email: string, role: BudgetSpaceRole) => request<void>(`${sharingPath(id)}/invitations`, { method: 'POST', body: JSON.stringify({ email, role }) }),
  resendInvite: (id: string, inviteId: string) => request<void>(`${sharingPath(id)}/invitations/${encodeURIComponent(inviteId)}/resend`, { method: 'POST' }),
  cancelInvite: (id: string, inviteId: string) => request<void>(`${sharingPath(id)}/invitations/${encodeURIComponent(inviteId)}`, { method: 'DELETE' }),
  acceptInvite: (token: string) => request<{ budgetSpaceId: string }>('/budget-spaces/invitations/accept', { method: 'POST', body: JSON.stringify({ token }) }),
  receivedInvites: () => request<ReceivedBudgetSpaceInvitation[]>('/budget-spaces/invitations'),
  acceptReceivedInvite: (id: string) =>
    request<{ budgetSpaceId: string }>(`/budget-spaces/invitations/${encodeURIComponent(id)}/accept`, { method: 'POST' }),
  changeWalletRole: (id: string, userId: string, role: BudgetSpaceRole) => request<void>(`${sharingPath(id)}/members/${encodeURIComponent(userId)}`, { method: 'PUT', body: JSON.stringify({ role }) }),
  removeWalletMember: (id: string, userId: string) => request<void>(`${sharingPath(id)}/members/${encodeURIComponent(userId)}`, { method: 'DELETE' }),
  leaveWallet: (id: string) => request<void>(`${sharingPath(id)}/membership`, { method: 'DELETE' }),
  createAccount: (data: CreateAccountRequest) => request<Account>('/accounts', { method: 'POST', body: JSON.stringify(data) }),
  updateAccount: (id: string, data: CreateAccountRequest) => request<Account>(`/accounts/${id}`, { method: 'PUT', body: JSON.stringify(data) }),
  archiveAccount: (id: string) => request<void>(`/accounts/${id}`, { method: 'DELETE' }),
  createCategory: (data: CreateCategoryRequest) => request<Category>('/categories', { method: 'POST', body: JSON.stringify(data) }),
  updateCategory: (id: string, data: CreateCategoryRequest) => request<Category>(`/categories/${id}`, { method: 'PUT', body: JSON.stringify(data) }),
  deleteCategory: (id: string) => request<void>(`/categories/${id}`, { method: 'DELETE' }),
  createTransaction: (data: CreateTransactionRequest) => request<Transaction>('/transactions', { method: 'POST', body: JSON.stringify(data) }),
  updateTransaction: (id: string, data: CreateTransactionRequest & { version: string }) => request<Transaction>(`/transactions/${id}`, { method: 'PUT', body: JSON.stringify(data) }),
  deleteTransaction: (id: string, version: string) => request<void>(`/transactions/${id}?version=${encodeURIComponent(version)}`, { method: 'DELETE' }),
  transferAccounts: () => request<TransferAccount[]>('/transfer-accounts'),
  transferCopy: (id: string) => request<TransferCopy>(`/transactions/${id}/transfer-copy`),
  createTransfer: (data: CreateTransferRequest) => request<void>('/transfers', { method: 'POST', body: JSON.stringify(data) }),
  report: (value: string, budgetSpaceId?: string) => { const [year, month] = value.split('-'); return walletRead<MonthlyReport>(`/reports/monthly?year=${year}&month=${Number(month)}`, budgetSpaceId) },
  reportRange: (from: string, to: string, budgetSpaceId?: string) => walletRead<DateRangeReport>(`/reports?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`, budgetSpaceId),
  login: (email: string, password: string) => request<AuthUser>('/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  logout: () => request<void>('/auth/logout', { method: 'POST' }),
  forgotPassword: (email: string) => request<unknown>('/auth/forgot-password', { method: 'POST', body: JSON.stringify({ email }) }),
  passwordResetLink: (userId: string, token: string) =>
    request<{ maskedEmail: string }>('/auth/reset-password/link', { method: 'POST', body: JSON.stringify({ userId, token }) }),
  resetPassword: (userId: string, token: string, newPassword: string) =>
    request<void>('/auth/reset-password', { method: 'POST', body: JSON.stringify({ userId, token, newPassword }) }),
  register: (email: string, password: string) => request<void>('/auth/register', { method: 'POST', body: JSON.stringify({ email, password }) }),
  confirmEmail: (userId: string, token: string, newEmail?: string) => request<void>('/auth/confirm-email', { method: 'POST', body: JSON.stringify({ userId, token, newEmail }) }),
  completeOnboarding: (data: CompleteOnboardingRequest) => request<AuthUser>('/auth/onboarding', { method: 'POST', body: JSON.stringify(data) }),
  me: () => request<AuthUser>('/auth/me'),
  updateProfile: (displayName: string, onboardingCompleted: boolean) => request<AuthUser>('/auth/profile', { method: 'PUT', body: JSON.stringify({ displayName, onboardingCompleted }) }),
  changeEmail: (data: ChangeEmailRequest) => request<AuthUser>('/auth/email', { method: 'PUT', body: JSON.stringify(data) }),
  changePassword: (data: ChangePasswordRequest) => request<void>('/auth/password', { method: 'PUT', body: JSON.stringify(data) }),
}

export function apiErrorMessage(error: unknown, fallback: string): string { return error instanceof ApiError && error.message ? error.message : fallback }
