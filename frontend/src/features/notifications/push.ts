import { t } from '@/shared/i18n/index'
import { notificationsApi } from './api'

export function supportsPush(): boolean {
  return window.isSecureContext && 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window
}

function decodeKey(value: string): Uint8Array<ArrayBuffer> {
  return Uint8Array.from(atob(value.replace(/-/g, '+').replace(/_/g, '/')), character => character.charCodeAt(0))
}

export async function registerPush(publicKey: string, label: string) {
  if (await Notification.requestPermission() !== 'granted')
    throw new Error(t('notifications.permissionDenied'))

  await navigator.serviceWorker.register('/notification-worker.js')
  const registration = await navigator.serviceWorker.ready
  const applicationServerKey = decodeKey(publicKey)
  let subscription = await registration.pushManager.getSubscription()
  if (subscription) {
    const subscribedKey = subscription.options.applicationServerKey
    const matches = subscribedKey?.byteLength === applicationServerKey.length &&
      new Uint8Array(subscribedKey).every((byte, index) => byte === applicationServerKey[index])
    if (!matches) {
      await subscription.unsubscribe()
      subscription = null
    }
  }
  subscription ??= await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey })
  const { keys } = subscription.toJSON()
  if (!keys?.p256dh || !keys.auth)
    throw new Error(t('notifications.deviceError'))
  return notificationsApi.device({ label, endpoint: subscription.endpoint, publicKey: keys.p256dh, auth: keys.auth })
}

export async function unsubscribeCurrentDevice(): Promise<void> {
  if (!supportsPush()) return
  const registration = await navigator.serviceWorker.getRegistration()
  const subscription = await registration?.pushManager.getSubscription()
  await subscription?.unsubscribe()
}
