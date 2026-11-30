import { afterEach, describe, expect, it, vi } from 'vitest'
import { session } from './api'
import { useBudgetSpace } from './budgetSpace'
import type { BudgetSpace } from './types'

const wallet = (id: string, role: BudgetSpace['role'], isShared: boolean): BudgetSpace => ({ id, role, isShared, name: id, isActive: true })

afterEach(() => {
  useBudgetSpace().reset()
  session.clear()
  vi.unstubAllGlobals()
})

describe('wallet access state', () => {
  it('drops a revoked wallet despite a list request that started before access was lost', async () => {
    const privateWallet = wallet('private', 'owner', false)
    const sharedWallet = wallet('home', 'editor', true)
    const state = useBudgetSpace()
    state.setSpaces([sharedWallet, privateWallet])
    state.select(sharedWallet.id)
    session.save({ user: { id: '1', email: 'invitee@example.test', isAdmin: false }, accessToken: 'test-auth-token' })
    let complete!: (response: Response) => void
    vi.stubGlobal('fetch', vi.fn(() => new Promise<Response>(resolve => { complete = resolve })))
    const oldRefresh = state.refresh()

    state.forget(sharedWallet.id)
    complete(new Response(JSON.stringify([sharedWallet, privateWallet])))
    await oldRefresh

    expect(state.active.value?.id).toBe(privateWallet.id)
    expect(state.spaces.value.map(item => item.id)).toEqual([privateWallet.id])
  })
})
