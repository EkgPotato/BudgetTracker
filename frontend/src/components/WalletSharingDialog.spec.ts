import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import type { BudgetSpace } from '@/types'
import WalletSharingDialog from './WalletSharingDialog.vue'

const refresh = vi.hoisted(() => vi.fn(async () => undefined))
vi.mock('@/budgetSpace', () => ({ useBudgetSpace: () => ({ refresh, forget: vi.fn() }) }))

describe('wallet sharing', () => {
  it('explains a missing role from an older API and lets the user retry safely', async () => {
    const legacyWallet = { id: 'home', name: 'Home', isActive: true } as BudgetSpace
    const wrapper = mount(WalletSharingDialog, {
      props: { modelValue: true, wallet: legacyWallet },
      global: {
        stubs: {
          AppDialog: { template: '<div><slot /><slot name="footer" /></div>' },
          ElButton: { template: '<button><slot /></button>' },
        },
      },
    })

    expect(wrapper.get('[role="status"]').text()).toContain('The API did not return a role')
    expect(wrapper.text()).not.toContain('sharing.undefined')
    expect(wrapper.find('form').exists()).toBe(false)
    await wrapper.findAll('button').find(button => button.text() === 'Refresh role')!.trigger('click')
    expect(refresh).toHaveBeenCalledOnce()
  })
})
