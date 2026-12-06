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

async function openPanel(path = '/notifications') {
  const router = createRouter({ history: createMemoryHistory(), routes: [
    { path: '/notifications', component: NotificationsView },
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
    const wrapper = await openPanel('/notifications?bill=internet')
    const dialog = wrapper.get('[role="dialog"]')
    expect(dialog.get('h2').text()).toBe('Internet')
    const addRule = () => dialog.findAll('button').find(button => button.text() === 'Add lead time')!.trigger('click')
    await addRule()
    await addRule()
    await dialog.findAll('select')[0]!.setValue('months')
    await dialog.findAll('input[type="number"]')[0]!.setValue('2')
    await dialog.findAll('input[type="number"]')[1]!.setValue('3')
    const channels = dialog.findAll('input[type="checkbox"]')
    await channels[2]!.setValue(false)
    await channels[3]!.setValue(true)
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(mocks.bill).toHaveBeenCalledWith('internet', [
      { daysBefore: 0, calendarMonth: false, monthsBefore: 2, email: true, push: false },
      { daysBefore: 3, calendarMonth: false, email: false, push: true },
    ])
    expect(wrapper.text()).toContain('2 calendar months before (Email)')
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
    expect(dialog.find('input[type="number"]').exists()).toBe(false)
    await dialog.get('input:not([type])').setValue('Insurance renewal')
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(mocks.reminder).toHaveBeenCalledWith(undefined, {
      name: 'Insurance renewal', dueOn: walletDateToday(),
      rules: [{ daysBefore: 0, calendarMonth: false, email: true, push: false }],
    })
    expect(wrapper.text()).toContain('Insurance renewal')
    wrapper.unmount()
  })

  it('keeps an existing personal month rule and its channels editable', async () => {
    const data = panel()
    const rule = { daysBefore: 0, calendarMonth: true, email: false, push: true }
    data.reminders = [{ id: 'renewal', name: 'Renewal', dueOn: walletDateToday(), rules: [rule] }]
    mocks.get.mockResolvedValue(data)
    mocks.reminder.mockImplementation(async (id, draft) => ({ id, ...draft }))
    const wrapper = await openPanel()
    await wrapper.findAll('button').find(button => button.text() === 'Edit')!.trigger('click')
    const dialog = wrapper.get('[role="dialog"]')
    expect(dialog.get<HTMLSelectElement>('select').element.value).toBe('months')
    expect(dialog.get<HTMLInputElement>('input[type="number"]').element.value).toBe('1')
    await dialog.get('form').trigger('submit')
    await flushPromises()

    expect(mocks.reminder).toHaveBeenCalledWith('renewal', {
      name: 'Renewal', dueOn: walletDateToday(), rules: [rule],
    })
    wrapper.unmount()
  })

  it('shows save feedback within delivery settings', async () => {
    const wrapper = await openPanel()
    const delivery = wrapper.get('.delivery-settings')
    expect(delivery.get('button').text()).toBe('Save')
    expect(delivery.get('[role="status"]').text()).toBe('')
    await delivery.trigger('submit')
    await flushPromises()

    expect(delivery.get('[role="status"]').text()).toBe('Notification settings saved.')
    expect(delivery.get('button').text()).toBe('Save')
    wrapper.unmount()
  })
})
