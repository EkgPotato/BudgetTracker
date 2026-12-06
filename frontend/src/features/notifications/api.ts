import { request } from '@/shared/api/client'

export interface ReminderRule { daysBefore: number; calendarMonth: boolean; email: boolean; push: boolean; monthsBefore?: number }
export interface NotificationSettings { email: boolean; push: boolean; sendTime: string; language: 'pl' | 'en' }
export interface BillReminder { id: string; walletId: string; walletName: string; name: string; rules: ReminderRule[] }
export interface PersonalReminder { id: string; name: string; dueOn: string; rules: ReminderRule[] }
export interface NotificationDevice { id: string; label: string; registeredAt: string }
export interface NotificationPanel {
  settings: NotificationSettings
  emailAddress: string
  pushPublicKey: string | null
  bills: BillReminder[]
  reminders: PersonalReminder[]
  devices: NotificationDevice[]
}

export const notificationsApi = {
  get: () => request<NotificationPanel>('/notifications'),
  settings: (settings: NotificationSettings) =>
    request<void>('/notifications/settings', { method: 'PUT', body: JSON.stringify(settings) }),
  bill: (id: string, rules: ReminderRule[]) =>
    request<void>(`/notifications/bills/${id}`, { method: 'PUT', body: JSON.stringify({ rules }) }),
  reminder: (id: string | undefined, draft: Omit<PersonalReminder, 'id'>) =>
    request<PersonalReminder>(id ? `/notifications/reminders/${id}` : '/notifications/reminders', {
      method: id ? 'PUT' : 'POST',
      body: JSON.stringify(draft),
    }),
  deleteReminder: (id: string) => request<void>(`/notifications/reminders/${id}`, { method: 'DELETE' }),
  device: (device: { label: string; endpoint: string; publicKey: string; auth: string }) =>
    request<NotificationDevice>('/notifications/devices', { method: 'POST', body: JSON.stringify(device) }),
  deleteDevice: (id: string) => request<void>(`/notifications/devices/${id}`, { method: 'DELETE' }),
}
