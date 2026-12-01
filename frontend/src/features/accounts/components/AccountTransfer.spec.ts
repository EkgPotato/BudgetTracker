import { flushPromises, mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { storageKeys } from '@/shared/lib/browserStorage'
import AccountTransfer from './AccountTransfer.vue'

const { transferAccounts, createTransfer } = vi.hoisted(() => ({ transferAccounts: vi.fn(), createTransfer: vi.fn() }))
vi.mock('@/shared/api/client', () => ({
  api: { transferAccounts, createTransfer },
  apiErrorMessage: (_error: unknown, fallback: string) => fallback,
}))

describe('transfer submission', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    transferAccounts.mockReset()
    createTransfer.mockReset()
    localStorage.removeItem(storageKeys.locale)
  })

  it('confirms a saved transfer even when refreshing accounts fails and ignores repeated submissions', async () => {
    transferAccounts.mockResolvedValueOnce([
      { id: 'a', name: 'A', budgetSpaceId: 'private', budgetSpaceName: 'Private' },
      { id: 'b', name: 'B', budgetSpaceId: 'private', budgetSpaceName: 'Private' },
    ]).mockRejectedValueOnce(new Error('offline'))
    let finish!: () => void
    createTransfer.mockImplementation(() => new Promise<void>(resolve => { finish = resolve }))
    const wrapper = mount(AccountTransfer, { global: { stubs: ['el-select', 'el-option', 'ElOptionGroup', 'el-input', 'el-date-picker', 'el-button'] } })
    await flushPromises()
    ;(wrapper.vm as unknown as { form: { amount: number } }).form.amount = 10

    await wrapper.find('form').trigger('submit')
    await wrapper.find('form').trigger('submit')
    expect(createTransfer).toHaveBeenCalledTimes(1)
    finish()
    await flushPromises()

    expect(wrapper.emitted('transferred')).toHaveLength(1)
    expect(wrapper.text()).toContain('Transfer saved.')
    expect(wrapper.text()).toContain('Saved successfully, but the data could not be refreshed.')
    expect(wrapper.text()).not.toContain('Unable to make the transfer.')
  })

  it('offers accounts from different wallets and sends the shared note explicitly', async () => {
    transferAccounts.mockResolvedValue([
      { id: 'a', name: 'My account', budgetSpaceId: 'private', budgetSpaceName: 'Private' },
      { id: 'b', name: 'Shared account', budgetSpaceId: 'home', budgetSpaceName: 'Home' },
    ])
    createTransfer.mockResolvedValue(undefined)
    const wrapper = mount(AccountTransfer, {
      props: { budgetSpaceId: 'private' },
      global: { stubs: ['el-select', 'el-option', 'ElOptionGroup', 'el-input', 'el-date-picker', 'el-button'] },
    })
    await flushPromises()
    const { form } = wrapper.vm as unknown as { form: { sourceAccountId: string; destinationAccountId: string; amount: number; description: string } }

    expect(form.sourceAccountId).toBe('a')
    expect(form.destinationAccountId).toBe('')
    expect(wrapper.text()).toContain('People with access to either wallet can see this note.')
    Object.assign(form, { destinationAccountId: 'b', amount: 40, description: 'Groceries' })
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    expect(createTransfer).toHaveBeenCalledWith(expect.objectContaining({ sourceAccountId: 'a', destinationAccountId: 'b', amount: 40, description: 'Groceries', shareNote: true }))
  })
})
