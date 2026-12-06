import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ElSelect } from 'element-plus'
import { installElementPlus } from '@/app/plugins/elementPlus'
import CategoriesView from './CategoriesView.vue'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import { ApiError } from '@/shared/api/client'

const { categories, createCategory } = vi.hoisted(() => ({ categories: vi.fn(), createCategory: vi.fn() }))
vi.mock('@/shared/api/client', async importOriginal => ({
  ApiError: (await importOriginal<typeof import('@/shared/api/client')>()).ApiError,
  api: { categories, createCategory },
  apiErrorMessage: (_error: unknown, fallback: string) => fallback,
}))

describe('categories', () => {
  let pinia: Pinia

  beforeEach(() => {
    pinia = createPinia()
    setActivePinia(pinia)
    vi.clearAllMocks()
    categories.mockResolvedValue([
      { id: 'home', name: 'Home', appliesTo: 'expense', budgetSpaceId: 'space', sortOrder: 1 },
      { id: 'bills', name: 'Bills', appliesTo: 'expense', budgetSpaceId: 'space', parentCategoryId: 'home', sortOrder: 2 },
    ])
    useBudgetSpace().setSpaces([{ id: 'space', name: 'Home budget', isActive: true, role: 'owner', isShared: false }])
  })

  it('shows the subcategories when the parent category matches search', async () => {
    const wrapper = mount(CategoriesView, { global: { plugins: [pinia, installElementPlus] } })
    await flushPromises()
    await wrapper.get('input[type="search"]').setValue('Home')
    expect(wrapper.text()).toContain('Bills')
    wrapper.unmount()
  })

  it('combines a category type filter with a matching subcategory name', async () => {
    categories.mockResolvedValue([
      { id: 'home', name: 'Home', appliesTo: 'expense', budgetSpaceId: 'space', sortOrder: 1 },
      { id: 'bills', name: 'Bills', appliesTo: 'expense', budgetSpaceId: 'space', parentCategoryId: 'home', sortOrder: 2 },
      { id: 'work', name: 'Work income', appliesTo: 'income', budgetSpaceId: 'space', sortOrder: 3 },
      { id: 'paid', name: 'Bills paid', appliesTo: 'income', budgetSpaceId: 'space', parentCategoryId: 'work', sortOrder: 4 },
    ])
    const wrapper = mount(CategoriesView, { global: { plugins: [pinia, installElementPlus] } })
    await flushPromises()
    await wrapper.get('input[type="search"]').setValue('Bills')
    wrapper.get('.category-filters').getComponent(ElSelect).vm.$emit('update:modelValue', 'income')
    await flushPromises()
    expect(wrapper.get('.category-tree').text()).toContain('Work income')
    expect(wrapper.get('.category-tree').text()).toContain('Bills paid')
    expect(wrapper.get('.category-tree').text()).not.toContain('Home')
    wrapper.unmount()
  })

  it('explains duplicate root and subcategory names separately', async () => {
    createCategory.mockRejectedValue(new ApiError(409, 'Duplicate category', {}, 'CategoryNameAlreadyExists'))
    const wrapper = mount(CategoriesView, { global: { plugins: [pinia], stubs: ['el-input', 'el-select', 'el-option', 'el-button'] } })
    await flushPromises()
    const { form } = wrapper.vm as unknown as { form: { name: string; parentCategoryId: string } }
    form.name = 'Bills'
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toContain('A main category with this name')
    form.parentCategoryId = 'home'
    await wrapper.get('form').trigger('submit')
    await flushPromises()
    expect(wrapper.get('[role="alert"]').text()).toContain('A subcategory with this name')
  })

  it('prevents duplicate category submissions while saving', async () => {
    let finish!: () => void
    createCategory.mockImplementation(() => new Promise<void>(resolve => { finish = resolve }))
    const wrapper = mount(CategoriesView, { global: { plugins: [pinia], stubs: ['el-input', 'el-select', 'el-option', 'el-button'] } })
    await flushPromises()
    ;(wrapper.vm as unknown as { form: { name: string } }).form.name = 'Transport'
    await wrapper.get('form').trigger('submit')
    await wrapper.get('form').trigger('submit')
    expect(createCategory).toHaveBeenCalledTimes(1)
    finish()
    await flushPromises()
    expect(wrapper.text()).toContain('Category saved.')
  })

  it('scopes category reads to the shared wallet and hides configuration from an editor', async () => {
    useBudgetSpace().setSpaces([{ id: 'space', name: 'Home budget', isActive: true, role: 'editor', isShared: true }])
    const wrapper = mount(CategoriesView, { global: { plugins: [pinia], stubs: ['el-input', 'el-select', 'el-option', 'el-button'] } })
    await flushPromises()

    expect(categories).toHaveBeenCalledWith('space')
    expect(wrapper.text()).toContain('Bills')
    expect(wrapper.find('form').exists()).toBe(false)
    expect(wrapper.find('.row-actions-trigger').exists()).toBe(false)
  })
})
