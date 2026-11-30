import { computed, ref } from 'vue'
import { api, session } from './api'
import type { BudgetSpace } from './types'

const storageKey = 'grosik.active-budget-space'
const activeId = ref(localStorage.getItem(storageKey) ?? '')
const spaces = ref<BudgetSpace[]>([])
const loaded = ref(false)
let refreshVersion = 0

export function useBudgetSpace() {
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
    if (id) localStorage.setItem(storageKey, id)
    else localStorage.removeItem(storageKey)
  }
  async function refresh(): Promise<void> {
    const token = session.token
    if (!token) return
    const version = ++refreshVersion
    const value = await api.spaces()
    if (version === refreshVersion && session.token === token) setSpaces(value)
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
}
