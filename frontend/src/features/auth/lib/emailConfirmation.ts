import type { RouteLocationNormalized } from 'vue-router'

export interface EmailConfirmation {
  userId: string
  token: string
  newEmail?: string
}

export function readEmailConfirmation(
  route: Pick<RouteLocationNormalized, 'fullPath' | 'query'>,
): EmailConfirmation | null {
  const fragment = new URLSearchParams(route.fullPath.split('#')[1])
  const newEmail = fragment.get('confirmEmail')
  if (newEmail) {
    const userId = fragment.get('confirmUserId')
    const token = fragment.get('confirmToken')
    return userId && token ? { userId, token, newEmail } : null
  }

  const { confirmUserId, confirmToken } = route.query
  return typeof confirmUserId === 'string' && confirmUserId && typeof confirmToken === 'string' && confirmToken
    ? { userId: confirmUserId, token: confirmToken }
    : null
}
