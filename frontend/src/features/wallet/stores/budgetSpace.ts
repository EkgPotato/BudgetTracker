import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { api } from '@/shared/api/client'
import { storageKeys } from '@/shared/lib/browserStorage'
import { useSessionStore } from '@/shared/stores/session'
import type { BudgetSpace } from '@/shared/api/types'

export const useBudgetSpace = defineStore('budgetSpace', () => {
  const session = useSessionStore()
  const activeId = ref(localStorage.getItem(storageKeys.activeWallet) ?? '')
  const spaces = ref<BudgetSpace[]>([])
  const loaded = ref(false)
  let refreshVersion = 0
  const active = computed(() => spaces.value.find(space => space.id === activeId.value) ?? null)
  const isOwner = computed(() => active.value?.role === 'owner')

  function setSpaces(value: BudgetSpace[]): void {
    spaces.value = value.filter(space => space.isActive !== false)
    if (!spaces.value.some(space => space.id === activeId.value)) {
      const fallback = spaces.value.find(space => space.role === 'owner' && !space.isShared) ?? spaces.value[0]
      select(fallback?.id ?? '')
    }
    loaded.value = true
  }
  function select(id: string): void {
    activeId.value = id
    if (id) localStorage.setItem(storageKeys.activeWallet, id)
    else localStorage.removeItem(storageKeys.activeWallet)
  }
  async function refresh(): Promise<void> {
    if (!session.user) return
    const revision = session.revision()
    const version = ++refreshVersion
    const value = await api.spaces()
    if (version === refreshVersion && session.revision() === revision) setSpaces(value)
  }
  function remember(space: BudgetSpace): void {
    ++refreshVersion
    setSpaces([...spaces.value.filter(existing => existing.id !== space.id), space])
    select(space.id)
  }
  function forget(id: string): void {
    ++refreshVersion
    setSpaces(spaces.value.filter(space => space.id !== id))
  }
  function reset(): void {
    ++refreshVersion
    spaces.value = []
    loaded.value = false
    select('')
  }
  return { spaces, activeId, active, isOwner, loaded, setSpaces, select, refresh, remember, forget, reset }
})
