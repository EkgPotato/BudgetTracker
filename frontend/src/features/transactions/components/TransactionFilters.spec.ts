import { mount } from '@vue/test-utils'
import { defineComponent, nextTick, reactive } from 'vue'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TransactionFilters } from '../composables/useTransactions'
import TransactionFiltersView from './TransactionFilters.vue'

async function openFilters(narrowScreen = true) {
  vi.stubGlobal('matchMedia', () => ({
    matches: narrowScreen,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }))
  const filters = reactive<TransactionFilters>({
    from: '2026-03-01',
    to: '2026-03-31',
    kinds: [],
    accountIds: [],
    categoryIds: [],
  })
  const wrapper = mount(TransactionFiltersView, {
    props: { filters, datePreset: 'month', accounts: [], categories: [] },
    global: {
      stubs: {
        ElButton: defineComponent({ template: '<button type="button"><slot /></button>' }),
        ElSelect: true,
        ElOption: true,
        ElTreeSelect: true,
        AppDialog: defineComponent({
          props: { modelValue: Boolean },
          template: '<div v-if="modelValue" role="dialog"><slot /></div>',
        }),
      },
    },
  })
  await nextTick()
  return { wrapper, filters }
}

afterEach(() => vi.unstubAllGlobals())

describe('mobile transaction date filter', () => {
  it('applies both dates only after a valid range is submitted', async () => {
    const { wrapper, filters } = await openFilters()
    await wrapper.get('.date-trigger').trigger('click')
    const [from, to] = wrapper.findAll('input[type="date"]')
    await from!.setValue('2026-04-04')
    await to!.setValue('2026-04-02')
    await wrapper.get('form').trigger('submit')

    expect(wrapper.find('[role="alert"]').exists()).toBe(true)
    expect([filters.from, filters.to]).toEqual(['2026-03-01', '2026-03-31'])
    expect(wrapper.emitted('update:datePreset')).toBeUndefined()

    await to!.setValue('2026-04-09')
    await wrapper.get('form').trigger('submit')

    expect([filters.from, filters.to]).toEqual(['2026-04-04', '2026-04-09'])
    expect(wrapper.emitted('update:datePreset')).toEqual([['custom']])
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
    wrapper.unmount()
  })

  it('leaves the selected range unchanged after canceling', async () => {
    const { wrapper, filters } = await openFilters()
    await wrapper.get('.date-trigger').trigger('click')
    const [from] = wrapper.findAll('input[type="date"]')
    await from!.setValue('2026-03-10')
    await wrapper.get('.app-dialog-actions button').trigger('click')

    expect([filters.from, filters.to]).toEqual(['2026-03-01', '2026-03-31'])
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
    wrapper.unmount()
  })
})

describe('desktop transaction date filter', () => {
  it('keeps the calendar open across both clicks and applies the selected range on submit', async () => {
    const { wrapper, filters } = await openFilters(false)
    await wrapper.get('.date-trigger').trigger('click')
    const [march, april] = wrapper.findAll('.el-date-table')
    const findDay = (month: typeof march, day: string) =>
      month!.findAll('td.available').find(cell => cell.text() === day)!

    await findDay(march, '28').trigger('click')
    expect(wrapper.find('[role="dialog"]').exists()).toBe(true)
    expect(wrapper.get('.app-dialog-actions button:last-child').attributes('disabled')).toBeDefined()
    expect([filters.from, filters.to]).toEqual(['2026-03-01', '2026-03-31'])

    await findDay(april, '3').trigger('click')
    expect(wrapper.get('.app-dialog-actions button:last-child').attributes('disabled')).toBeUndefined()
    expect(wrapper.findAll('input[type="date"]').map(field => (field.element as HTMLInputElement).value))
      .toEqual(['2026-03-28', '2026-04-03'])
    expect([filters.from, filters.to]).toEqual(['2026-03-01', '2026-03-31'])

    await wrapper.get('form').trigger('submit')

    expect([filters.from, filters.to]).toEqual(['2026-03-28', '2026-04-03'])
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
    wrapper.unmount()
  })
})
