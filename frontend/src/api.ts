import { ref } from 'vue'
import { locale, t } from './i18n'
import type { Account, AccountType, BudgetSpace, BudgetSpaceRole, BudgetSpaceSharing, Category, Dashboard, DateRangeReport, MonthlyReport, OperationKind, Transaction, TransactionKind, TransferAccount } from './types'

const apiBaseUrl = '/api'
const accessTokenKey = 'grosik.access-token'
const userKey = 'grosik.user'

export interface AuthUser { id: string; email: string; isAdmin: boolean; displayName?: string; onboardingCompleted?: boolean }
export interface AuthResult { accessToken: string; user: AuthUser }
export interface CreateAccountRequest { budgetSpaceId: string; name: string; description?: string; type: AccountType; openingBalance: number; openingBalanceDate?: string }
export interface CreateCategoryRequest { budgetSpaceId: string; name: string; description?: string; appliesTo: TransactionKind; parentCategoryId: string | null; sortOrder: number }
export interface CreateTransactionRequest { accountId: string; categoryId: string; kind: TransactionKind; amount: number; occurredOn: string; description: string }
export interface CreateTransferRequest { sourceAccountId: string; destinationAccountId: string; amount: number; occurredOn: string; description: string; shareNote: boolean }
export interface CompleteOnboardingRequest { displayName: string; budgetSpaceName: string; accountName: string; accountType: AccountType; openingBalance: number }
export interface ChangeEmailRequest { newEmail: string; currentPassword: string }
export interface ChangePasswordRequest { currentPassword: string; newPassword: string }
export interface TransactionPageRequest { offset: number; limit: number; budgetSpaceId?: string; from?: string; to?: string; kinds?: OperationKind[]; accountIds?: string[]; categoryIds?: string[] }
export interface TransactionPage { items: Transaction[]; total: number; offset: number; limit: number }

function transactionPageQuery(filters: TransactionPageRequest): string {
  const query = new URLSearchParams({ offset: String(filters.offset), limit: String(filters.limit) })
  if (filters.budgetSpaceId) query.set('budgetSpaceId', filters.budgetSpaceId)
  if (filters.from) query.set('from', filters.from)
  if (filters.to) query.set('to', filters.to)
  for (const kind of filters.kinds ?? []) query.append('kinds', kind)
  for (const id of filters.accountIds ?? []) query.append('accountIds', id)
  for (const id of filters.categoryIds ?? []) query.append('categoryIds', id)
  return query.toString()
}

function isAuthUser(value: unknown): value is AuthUser {
  if (typeof value !== 'object' || value === null) return false
  const candidate = value as Record<string, unknown>
  return typeof candidate.id === 'string' && typeof candidate.email === 'string' && typeof candidate.isAdmin === 'boolean'
}

function readStoredUser(): AuthUser | null {
  const storedValue = localStorage.getItem(userKey)
  if (!storedValue) return null
  try { const parsedValue: unknown = JSON.parse(storedValue); if (isAuthUser(parsedValue)) return parsedValue } catch { /* discard untrusted browser data */ }
  localStorage.removeItem(userKey); localStorage.removeItem(accessTokenKey)
  return null
}

const currentUser = ref<AuthUser | null>(readStoredUser())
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

export const session = {
  get token(): string | null { return localStorage.getItem(accessTokenKey) },
  get user(): AuthUser | null { return currentUser.value },
  save(result: AuthResult): void { localStorage.setItem(accessTokenKey, result.accessToken); this.updateUser(result.user) },
  updateUser(user: AuthUser): void { currentUser.value = user; localStorage.setItem(userKey, JSON.stringify(user)) },
  clear(): void { currentUser.value = null; localStorage.removeItem(accessTokenKey); localStorage.removeItem(userKey) },
  syncStorage(event: StorageEvent): void {
    if (event.key === userKey || event.key === null) currentUser.value = this.token ? readStoredUser() : null
  },
}

export class ApiError extends Error { constructor(public readonly status: number, message: string) { super(message); this.name = 'ApiError' } }

async function responseMessage(response: Response): Promise<string> {
  const body = await response.text()
  if (!body) return t('auth.operationFailed')
  try {
    const problem: unknown = JSON.parse(body)
    if (typeof problem === 'object' && problem !== null) {
      const data = problem as Record<string, unknown>
      if (typeof data.errors === 'object' && data.errors !== null) {
        const messages = Object.values(data.errors).flatMap(value => Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [])
        if (messages.length) return messages.join(' ')
      }
      if (typeof data.message === 'string') return data.message
      if (typeof data.title === 'string') return data.title
    }
  } catch { /* plain text is a supported fallback */ }
  return body
}

async function request<T>(path: string, init: RequestInit = {}, walletId?: string): Promise<T> {
  const headers = new Headers(init.headers)
  if (!(init.body instanceof FormData)) headers.set('Content-Type', 'application/json')
  const requestToken = session.token
  if (requestToken) headers.set('Authorization', `Bearer ${requestToken}`)
  headers.set('Accept-Language', locale.value)
  const response = await fetch(`${apiBaseUrl}${path}`, { ...init, headers })
  if (!response.ok) {
    if (response.status === 404 && walletId && requestToken && session.token === requestToken)
      walletAccessListeners.forEach(listener => listener(walletId))
    if (response.status === 401 && requestToken && session.token === requestToken) {
      session.clear()
      sessionExpiredListeners.forEach(listener => listener())
    }
    const message = response.status === 401 && path === '/auth/login'
      ? t('auth.invalidCredentials') : await responseMessage(response)
    throw new ApiError(response.status, message)
  }
  return response.status === 204 ? undefined as T : response.json() as Promise<T>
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
  createTransfer: (data: CreateTransferRequest) => request<void>('/transfers', { method: 'POST', body: JSON.stringify(data) }),
  report: (value: string, budgetSpaceId?: string) => { const [year, month] = value.split('-'); return walletRead<MonthlyReport>(`/reports/monthly?year=${year}&month=${Number(month)}`, budgetSpaceId) },
  reportRange: (from: string, to: string, budgetSpaceId?: string) => walletRead<DateRangeReport>(`/reports?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`, budgetSpaceId),
  login: (email: string, password: string) => request<AuthResult>('/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  register: (email: string, password: string) => request<void>('/auth/register', { method: 'POST', body: JSON.stringify({ email, password }) }),
  confirmEmail: (userId: string, token: string) => request<void>('/auth/confirm-email', { method: 'POST', body: JSON.stringify({ userId, token }) }),
  completeOnboarding: (data: CompleteOnboardingRequest) => request<AuthUser>('/auth/onboarding', { method: 'POST', body: JSON.stringify(data) }),
  me: () => request<AuthUser>('/auth/me'),
  updateProfile: (displayName: string, onboardingCompleted: boolean) => request<AuthUser>('/auth/profile', { method: 'PUT', body: JSON.stringify({ displayName, onboardingCompleted }) }),
  changeEmail: (data: ChangeEmailRequest) => request<AuthUser>('/auth/email', { method: 'PUT', body: JSON.stringify(data) }),
  changePassword: (data: ChangePasswordRequest) => request<void>('/auth/password', { method: 'PUT', body: JSON.stringify(data) }),
}

export function apiErrorMessage(error: unknown, fallback: string): string { return error instanceof ApiError && error.message ? error.message : fallback }
