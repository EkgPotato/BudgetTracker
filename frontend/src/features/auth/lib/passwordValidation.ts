import { ApiError } from '@/shared/api/client'

export function passwordValidationMessages(error: unknown): string[] {
  if (!(error instanceof ApiError)) return []
  const entries = Object.entries(error.validationErrors)
  const isPasswordError = (key: string) => key.startsWith('Password') || key === 'password' || key === 'newPassword'
  return entries.every(([key]) => isPasswordError(key)) ? entries.flatMap(([, messages]) => messages) : []
}
