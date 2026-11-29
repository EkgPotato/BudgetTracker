import { computed, ref } from 'vue'
import type { BudgetSpace } from './types'

const storageKey = 'grosik.active-budget-space'
const activeId = ref(localStorage.getItem(storageKey) ?? '')
const spaces = ref<BudgetSpace[]>([])

export function useBudgetSpace() {
  const active = computed(() => spaces.value.find(space => space.id === activeId.value) ?? null)
  function setSpaces(value: BudgetSpace[]): void {
    spaces.value = value.filter(space => space.isActive !== false)
    if (!spaces.value.some(space => space.id === activeId.value)) select(spaces.value[0]?.id ?? '')
  }
  function select(id: string): void {
    activeId.value = id
    if (id) localStorage.setItem(storageKey, id)
    else localStorage.removeItem(storageKey)
  }
  return { spaces, activeId, active, setSpaces, select }
}
