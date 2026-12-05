self.addEventListener('push', event => {
  const message = event.data?.json()
  if (typeof message?.body !== 'string') return
  event.waitUntil(self.registration.showNotification('Podlicz', {
    body: message.body,
    tag: message.tag,
    icon: '/podlicz/app-icon-192.png',
  }))
})

self.addEventListener('notificationclick', event => {
  event.notification.close()
  event.waitUntil((async () => {
    const path = '/powiadomienia'
    const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true })
    const destination = windows.find(client => new URL(client.url).pathname === path)
    if (destination) {
      await destination.focus()
      return
    }
    await self.clients.openWindow(path)
  })())
})
