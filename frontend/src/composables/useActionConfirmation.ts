import { ref, shallowRef } from 'vue'

export interface ActionConfirmation {
  title: string
  description: string
  subject: string
  confirmLabel: string
  run: () => Promise<void>
}

export function useActionConfirmation() {
  const confirmation = shallowRef<ActionConfirmation>()
  const confirmationOpen = ref(false)

  function requestConfirmation(options: ActionConfirmation): void {
    confirmation.value = options
    confirmationOpen.value = true
  }

  function confirmAction(): void {
    if (!confirmationOpen.value || !confirmation.value) return
    confirmationOpen.value = false
    void confirmation.value.run()
  }

  return { confirmation, confirmationOpen, requestConfirmation, confirmAction }
}
