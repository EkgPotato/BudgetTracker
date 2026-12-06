import { flushPromises, mount } from '@vue/test-utils'
import { ElConfigProvider } from 'element-plus'
import en from 'element-plus/es/locale/lang/en'
import pl from 'element-plus/es/locale/lang/pl'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { installElementPlus } from '@/app/plugins/elementPlus'
import { locale, setLocale } from '@/shared/i18n/index'
import MonthlyLimitsPanel from './MonthlyLimitsPanel.vue'

vi.mock('@/shared/api/client', () => ({
  api: { categories: vi.fn().mockResolvedValue([]) },
  apiErrorMessage: (_error: unknown, fallback: string) => fallback,
}))

vi.mock('@/features/wallet/api/planning', () => ({
  walletPlanningApi: { limits: vi.fn().mockResolvedValue([]) },
}))

vi.mock('@/features/wallet/lib/planningDate', async importOriginal => ({
  ...await importOriginal<typeof import('@/features/wallet/lib/planningDate')>(),
  walletDateToday: () => '2026-12-05',
}))

describe('monthly limits', () => {
  afterEach(() => setLocale('en'))

  it('updates the month picker display when the language changes', async () => {
    setLocale('pl')
    const wrapper = mount(defineComponent({
      setup: () => () => h(ElConfigProvider, { locale: locale.value === 'pl' ? pl : en },
        { default: () => h(MonthlyLimitsPanel, { walletId: 'wallet' }) }),
    }), { global: { plugins: [installElementPlus] } })
    await flushPromises()

    const month = wrapper.get<HTMLInputElement>('.limit-month input')
    expect(month.element.value).toBe('grudzień 2026')

    setLocale('en')
    await flushPromises()
    expect(month.element.value).toBe('December 2026')
    wrapper.unmount()
  })
})
