import { formatDate } from '@/shared/i18n/index'

const walletTimeZone = 'Europe/Warsaw'
const dayFormatter = new Intl.DateTimeFormat('sv-SE', {
  timeZone: walletTimeZone,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
})

export function walletDateToday(): string {
  const parts = dayFormatter.formatToParts(new Date())
  const year = parts.find(part => part.type === 'year')?.value
  const month = parts.find(part => part.type === 'month')?.value
  const day = parts.find(part => part.type === 'day')?.value
  return `${year}-${month}-${day}`
}

export function formatWalletDay(day: string): string {
  return formatDate(`${day}T00:00:00Z`, { day: '2-digit', month: 'short', year: 'numeric', timeZone: walletTimeZone })
}

export function formatWalletMonth(month: string): string {
  return formatDate(`${month}-01T00:00:00Z`, { month: 'long', year: 'numeric', timeZone: walletTimeZone })
}
