import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { useSessionStore } from '@/shared/stores/session'
import { useBudgetSpace } from './budgetSpace'
import type { BudgetSpace } from '@/shared/api/types'

const wallet = (id: string, role: BudgetSpace['role'], isShared: boolean): BudgetSpace => ({ id, role, isShared, name: id, isActive: true })

beforeEach(() => { setActivePinia(createPinia()) })

afterEach(() => {
  useBudgetSpace().reset()
  useSessionStore().clear()
  vi.unstubAllGlobals()
})

describe('wallet access state', () => {
  it('drops a revoked wallet despite a list request that started before access was lost', async () => {
    const privateWallet = wallet('private', 'owner', false)
    const sharedWallet = wallet('home', 'editor', true)
    const state = useBudgetSpace()
    state.setSpaces([sharedWallet, privateWallet])
    state.select(sharedWallet.id)
    useSessionStore().save({ user: { id: '1', email: 'invitee@example.test', isAdmin: false }, accessToken: 'test-auth-token' })
    let complete!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(resolve => { complete = resolve })))
    const oldRefresh = state.refresh()

    state.forget(sharedWallet.id)
    complete(new Response(JSON.stringify([sharedWallet, privateWallet])))
    await oldRefresh

    expect(state.active?.id).toBe(privateWallet.id)
    expect(state.spaces.map(item => item.id)).toEqual([privateWallet.id])
  })
})
