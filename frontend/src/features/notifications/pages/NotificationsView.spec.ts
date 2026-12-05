import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { walletDateToday } from '@/features/wallet/lib/planningDate'
import { setLocale } from '@/shared/i18n/index'
import type { NotificationPanel } from '../api'
import NotificationsView from './NotificationsView.vue'

const mocks = vi.hoisted(() => ({ get: vi.fn(), bill: vi.fn(), reminder: vi.fn(), settings: vi.fn() }))
vi.mock('../api', () => ({ notificationsApi: mocks }))

function panel(): NotificationPanel {
  return {
    settings: { email: false, push: false, sendTime: '09:00:00', language: 'en' },
    emailAddress: 'person@example.test',
    pushPublicKey: null,
    bills: [{ id: 'internet', walletId: 'home', walletName: 'Household', name: 'Internet', rules: [] }],
    reminders: [],
    devices: [],
  }
}

async function openPanel(path = '/powiadomienia') {
  const router = createRouter({ history: createMemoryHistory(), routes: [
    { path: '/powiadomienia', component: NotificationsView },
  ] })
  await router.push(path)
  const wrapper = mount(NotificationsView, { global: {
    plugins: [router],
    stubs: {
      AppDialog: { props: ['modelValue', 'title'], template: '<section v-if="modelValue" role="dialog"><h2>{{ title }}</h2><slot /></section>' },
      ElButton: { template: '<button type="button"><slot /></button>' },
    },
  } })
  await flushPromises()
  return wrapper
}

describe('notification panel', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    setLocale('en')
    mocks.get.mockResolvedValue(panel())
  })

  it('opens the requested bill and saves separate email and push lead times', async () => {
    const wrapper = await openPanel('/powiadomienia?bill=internet')
    const dialog = wrapper.get('[role="dialog"]')
    expect(dialog.get('h2').text()).toBe('Internet')
    const addRule = () => dialog.findAll('button').find(button => button.text() === 'Add lead time')!.trigger('click')
    await addRule()
    await addRule()
    await dialog.findAll('select')[0]!.setValue('-1')
    await dialog.findAll('select')[1]!.setValue('3')
    const channels = dialog.findAll('input[type="checkbox"]')
    await channels[2]!.setValue(false)
    await channels[3]!.setValue(true)
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(mocks.bill).toHaveBeenCalledWith('internet', [
      { daysBefore: 0, calendarMonth: true, email: true, push: false },
      { daysBefore: 3, calendarMonth: false, email: false, push: true },
    ])
    expect(wrapper.text()).toContain('1 calendar month before (Email)')
    expect(wrapper.text()).toContain('3 days before (Push)')
    wrapper.unmount()
  })

  it('creates a personal reminder using today as the editable initial date', async () => {
    const wrapper = await openPanel()
    mocks.reminder.mockImplementation(async (_id, draft) => ({ id: 'personal', ...draft }))
    await wrapper.findAll('button').find(button => button.text() === 'Add reminder')!.trigger('click')
    const dialog = wrapper.get('[role="dialog"]')
    const date = dialog.get<HTMLInputElement>('input[type="date"]')
    expect(date.element.value).toBe(walletDateToday())
    await dialog.get('input:not([type])').setValue('Insurance renewal')
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(mocks.reminder).toHaveBeenCalledWith(undefined, expect.objectContaining({ name: 'Insurance renewal', dueOn: walletDateToday() }))
    expect(wrapper.text()).toContain('Insurance renewal')
    wrapper.unmount()
  })
})
