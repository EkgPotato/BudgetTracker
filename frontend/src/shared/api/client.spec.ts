import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { setLocale } from '@/shared/i18n/index'
import { storageKeys } from '@/shared/lib/browserStorage'
import { useSessionStore } from '@/shared/stores/session'
import { api, ApiError, onSessionExpired, onWalletAccessLost, restoreSession } from './client'

const user = { id: '1', email: 'user@example.test', isAdmin: false }
const subscriptions: (() => void)[] = []

beforeEach(() => { setActivePinia(createPinia()) })

afterEach(() => {
  for (const unsubscribe of subscriptions.splice(0)) unsubscribe()
  setLocale('en')
  localStorage.clear()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('session persistence', () => {
  it('discards credentials stored by the previous version and restores the current session by cookie', async () => {
    localStorage.setItem(storageKeys.session, JSON.stringify({ accessToken: 'stale-token', user }))
    const session = useSessionStore()
    expect(session.user).toBeNull()
    expect(localStorage.getItem(storageKeys.session)).toBeNull()
    const fetchSession = vi.fn().mockResolvedValue(new Response(JSON.stringify(user)))
    vi.stubGlobal('fetch', fetchSession)

    await restoreSession()

    expect(session.user).toEqual(user)
    expect(fetchSession).toHaveBeenCalledOnce()
    expect(fetchSession.mock.calls[0][0]).toBe('/api/auth/me')
    expect(fetchSession.mock.calls[0][1].headers.has('Authorization')).toBe(false)
  })

  it('clears the session after an unauthorized API response', async () => {
    const session = useSessionStore()
    session.publish(user)
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('', { status: 401 })))

    const expired = vi.fn()
    subscriptions.push(onSessionExpired(expired))

    await expect(api.dashboard()).rejects.toBeInstanceOf(ApiError)
    expect(session.user).toBeNull()
    expect(expired).toHaveBeenCalledOnce()
  })

  it('keeps the session when access is forbidden', async () => {
    const session = useSessionStore()
    session.publish(user)
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('', { status: 403 })))
    const expired = vi.fn()
    subscriptions.push(onSessionExpired(expired))

    await expect(api.dashboard()).rejects.toMatchObject({ status: 403 })
    expect(session.user).toEqual(user)
    expect(expired).not.toHaveBeenCalled()
  })

  it('does not expire a new session when an older request returns 401', async () => {
    const session = useSessionStore()
    session.publish(user)
    let resolveResponse!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn().mockImplementation(() => new Promise<Response>(resolve => { resolveResponse = resolve })))
    const expired = vi.fn()
    subscriptions.push(onSessionExpired(expired))
    const request = api.dashboard()
    const nextUser = { id: '2', email: 'other@example.test', isAdmin: false }
    localStorage.setItem(storageKeys.sessionRevision, 'new-revision')
    resolveResponse(new Response('', { status: 401 }))

    await expect(request).rejects.toMatchObject({ status: 401 })
    expect(session.revision()).toBe('new-revision')
    expect(expired).not.toHaveBeenCalled()
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify(nextUser))))
    await restoreSession(true)
    expect(session.user).toEqual(nextUser)
  })

  it('reports bad login credentials without triggering session expiry', async () => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(new Response('{"requestToken":"csrf"}'))
      .mockResolvedValueOnce(new Response('', { status: 401 })))
    const expired = vi.fn()
    subscriptions.push(onSessionExpired(expired))

    await expect(api.login('user@example.test', 'bad-password')).rejects.toMatchObject({ status: 401, message: expect.stringContaining('email') })
    expect(expired).not.toHaveBeenCalled()
  })

  it('shows the localized detail from a Problem Details response', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({
      status: 409,
      title: 'Conflict',
      detail: 'Konto o tej nazwie już istnieje.',
      code: 'AccountNameAlreadyExists',
    }), { status: 409, headers: { 'Content-Type': 'application/problem+json' } })))

    await expect(api.dashboard()).rejects.toMatchObject({ status: 409, message: 'Konto o tej nazwie już istnieje.' })
  })

  it('sends the selected locale with API requests', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('{}', { status: 200 })))

    setLocale('pl')
    await api.dashboard()

    const [, options] = vi.mocked(fetch).mock.calls[0]
    expect((options?.headers as Headers).get('Accept-Language')).toBe('pl')
  })

  it('sends page and repeated filter parameters to the transaction endpoint', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('{"items":[],"total":0,"offset":25,"limit":25}', { status: 200 })))

    await api.transactionPage({ offset: 25, limit: 25, budgetSpaceId: 'wallet-1', kinds: ['expense', 'transferDebit'], accountIds: ['account-1'], from: '2026-01-01', sortBy: 'amount', sortDirection: 'descending' })

    const [url] = vi.mocked(fetch).mock.calls[0]
    const parsed = new URL(String(url), 'http://localhost')
    expect(parsed.pathname).toBe('/api/transactions/page')
    expect(parsed.searchParams.get('offset')).toBe('25')
    expect(parsed.searchParams.get('budgetSpaceId')).toBe('wallet-1')
    expect(parsed.searchParams.getAll('kinds')).toEqual(['expense', 'transferDebit'])
    expect(parsed.searchParams.get('accountIds')).toBe('account-1')
    expect(parsed.searchParams.get('from')).toBe('2026-01-01')
    expect(parsed.searchParams.get('sortBy')).toBe('amount')
    expect(parsed.searchParams.get('sortDirection')).toBe('descending')
  })

  it('keeps the user in memory and publishes only a non-sensitive cross-tab revision', () => {
    const session = useSessionStore()
    session.publish(user)

    expect(session.user).toEqual(user)
    expect(session.revision()).toBeTruthy()
    expect(localStorage.getItem(storageKeys.session)).toBeNull()
  })

  it('notifies about a wallet scoped 404 without expiring the session', async () => {
    const session = useSessionStore()
    session.publish(user)
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('', { status: 404 })))
    const accessLost = vi.fn()
    subscriptions.push(onWalletAccessLost(accessLost))

    await expect(api.accounts('wallet-1')).rejects.toMatchObject({ status: 404 })
    expect(accessLost).toHaveBeenCalledWith('wallet-1')
    expect(session.user).toEqual(user)
  })

  it('redeems an invitation via POST without including its token in the request URL', async () => {
    vi.stubGlobal('fetch', vi.fn()
      .mockResolvedValueOnce(new Response('{"requestToken":"csrf"}'))
      .mockResolvedValueOnce(new Response('{"budgetSpaceId":"wallet-1"}')))

    await expect(api.acceptInvite('test-token')).resolves.toEqual({ budgetSpaceId: 'wallet-1' })
    expect(fetch).toHaveBeenCalledWith('/api/budget-spaces/invitations/accept', expect.objectContaining({ method: 'POST', body: '{"token":"test-token"}' }))
    expect((vi.mocked(fetch).mock.calls[1][1]?.headers as Headers).get('X-CSRF-TOKEN')).toBe('csrf')
  })
})
