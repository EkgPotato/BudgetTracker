<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { ApiError, api, apiErrorMessage } from '@/shared/api/client'
import ActionConfirmationDialog from '@/shared/ui/ActionConfirmationDialog.vue'
import { useActionConfirmation } from '@/shared/composables/useActionConfirmation'
import RowActions from '@/shared/ui/RowActions.vue'
import { locale, t } from '@/shared/i18n/index'
import { storeToRefs } from 'pinia'
import { useBudgetSpace } from '@/features/wallet/stores/budgetSpace'
import type { Category, TransactionKind } from '@/shared/api/types'
import '@/shared/i18n/locales/operationMessages'

const categories = ref<Category[]>([])
const error = ref('')
const search = ref('')
const kindFilter = ref<TransactionKind | ''>('')
const busy = ref(false)
const saved = ref('')
const editing = ref<Category | null>(null)
const { confirmation, confirmationOpen, requestConfirmation, confirmAction } = useActionConfirmation()
const budgetSpace = useBudgetSpace()
const { activeId, isOwner } = storeToRefs(budgetSpace)
const { refresh } = budgetSpace
const form = ref({ name: '', description: '', appliesTo: 'expense' as TransactionKind, parentCategoryId: '' })
const scoped = computed(() => categories.value.filter(category => category.budgetSpaceId === activeId.value && category.isActive !== false))
const mainCategories = computed(() => scoped.value.filter(category => !category.parentCategoryId).sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name, locale.value)))
const parents = computed(() => mainCategories.value.filter(category => category.appliesTo === form.value.appliesTo && category.id !== editing.value?.id))
const normalizedSearch = computed(() => search.value.trim().toLocaleLowerCase(locale.value))
function children(parentId: string): Category[] { return scoped.value.filter(category => category.parentCategoryId === parentId).sort((a, b) => a.sortOrder - b.sortOrder || a.name.localeCompare(b.name, locale.value)) }
function isVisible(category: Category): boolean { const query = normalizedSearch.value; return !query || category.name.toLocaleLowerCase(locale.value).includes(query) || children(category.id).some(child => child.name.toLocaleLowerCase(locale.value).includes(query)) }
function visibleChildren(category: Category): Category[] { const query = normalizedSearch.value; return !query || category.name.toLocaleLowerCase(locale.value).includes(query) ? children(category.id) : children(category.id).filter(child => child.name.toLocaleLowerCase(locale.value).includes(query)) }
const visibleCategories = computed(() => mainCategories.value.filter(category =>
  (!kindFilter.value || category.appliesTo === kindFilter.value) && isVisible(category)))
function categoryActions(category: Category) {
  return [
    { label: t('finance.categories.edit'), run: () => edit(category) },
    { label: t('finance.categories.delete'), run: () => remove(category), danger: true },
  ]
}
async function load(): Promise<void> { categories.value = activeId.value ? await api.categories(activeId.value) : [] }
function showWriteError(caught: unknown): void {
  error.value = apiErrorMessage(caught, t('finance.categories.saveError'))
  if (caught instanceof ApiError && caught.status === 404) void refresh().catch(() => undefined)
}
function reset(): void { editing.value = null; form.value = { name: '', description: '', appliesTo: 'expense', parentCategoryId: '' } }
function edit(category: Category): void { editing.value = category; form.value = { name: category.name, description: category.description ?? '', appliesTo: category.appliesTo, parentCategoryId: category.parentCategoryId ?? '' } }
async function save(): Promise<void> {
  if (busy.value || !activeId.value || !isOwner.value) return
  error.value = ''; saved.value = ''; busy.value = true
  const request = { ...form.value, budgetSpaceId: activeId.value, parentCategoryId: form.value.parentCategoryId || null, sortOrder: editing.value?.sortOrder ?? categories.value.length }
  try { if (editing.value) await api.updateCategory(editing.value.id, request); else await api.createCategory(request); reset(); saved.value = t('operations.categorySaved'); await load() }
  catch (caught: unknown) {
    if (caught instanceof ApiError && caught.code === 'CategoryNameAlreadyExists') {
      error.value = t(request.parentCategoryId ? 'finance.categories.duplicateChild' : 'finance.categories.duplicateRoot')
    } else {
      showWriteError(caught)
    }
  }
  finally { busy.value = false }
}
function remove(category: Category): void {
  requestConfirmation({
    title: t('finance.categories.deleteTitle'),
    description: t(category.parentCategoryId ? 'finance.categories.deleteConfirm' : 'finance.categories.deleteParentConfirm'),
    subject: category.name,
    confirmLabel: t('finance.categories.delete'),
    async run() {
      if (!isOwner.value) return
      busy.value = true
      try { await api.deleteCategory(category.id); await load() }
      catch (caught: unknown) { showWriteError(caught) }
      finally { busy.value = false }
    },
  })
}
onMounted(() => { void load().catch(caught => { error.value = apiErrorMessage(caught, t('finance.categories.loadError')) }) })
</script>

<template><div class="categories-page">
  <section class="categories-hero"><div><p class="section-kicker">{{ t('finance.categories.kicker') }}</p><h2>{{ t('finance.categories.title') }}</h2><p>{{ t('finance.categories.subtitle') }}</p></div><span>{{ t('finance.categories.count', { count: scoped.length }) }}</span></section>
  <p v-if="error" class="notice" role="alert">{{ error }}</p><p v-if="saved" class="success" role="status">{{ saved }}</p>
  <div class="categories-grid">
    <section class="panel">
      <div class="panel-title"><div><h2>{{ t('finance.categories.mainCategories') }}</h2><p class="muted">{{ t('finance.categories.searchHint') }}</p></div></div>
      <div class="category-filters">
        <el-input v-model.trim="search" type="search"
          :aria-label="t('finance.categories.searchLabel')" :placeholder="t('finance.categories.searchPlaceholder')" />
        <el-select v-model="kindFilter" :aria-label="t('finance.categories.filterKind')" :empty-values="[null, undefined]">
          <el-option value="" :label="t('finance.categories.allKinds')" />
          <el-option value="expense" :label="t('finance.categories.expenseKind')" />
          <el-option value="income" :label="t('finance.categories.incomeKind')" />
        </el-select>
      </div>
      <div v-if="visibleCategories.length" class="category-tree">
        <article v-for="category in visibleCategories" :key="category.id" class="category-group" :class="category.appliesTo">
          <div class="category-main">
            <div><strong>{{ category.name }}</strong><small>{{ category.appliesTo === 'expense' ? '− ' : '+ ' }}{{ category.appliesTo === 'expense' ? t('finance.categories.expense') : t('finance.categories.income') }}<template v-if="category.description"> · {{ category.description }}</template></small></div>
            <RowActions v-if="isOwner" :row-name="category.name" :actions="categoryActions(category)" :disabled="busy" />
          </div>
          <ul v-if="visibleChildren(category).length">
            <li v-for="child in visibleChildren(category)" :key="child.id">
              <i>↳</i><span>{{ child.name }}<small v-if="child.description"> · {{ child.description }}</small></span>
              <RowActions v-if="isOwner" :row-name="child.name" :actions="categoryActions(child)" :disabled="busy" />
            </li>
          </ul>
        </article>
      </div>
      <p v-else class="empty">{{ t('finance.categories.noMatches') }}</p>
    </section>
    <section v-if="isOwner" class="panel"><h2>{{ editing ? t('finance.categories.edit') : t('finance.categories.addCategory') }}</h2><p class="muted">{{ t('finance.categories.parentHint') }}</p><form @submit.prevent="save"><label>{{ t('finance.categories.name') }}<el-input v-model.trim="form.name" required :placeholder="t('finance.categories.namePlaceholder')" /></label><label>{{ t('finance.categories.description') }}<el-input v-model.trim="form.description" :placeholder="t('finance.categories.descriptionPlaceholder')" /></label><label>{{ t('finance.categories.kind') }}<el-select v-model="form.appliesTo" @change="form.parentCategoryId=''"><el-option value="expense" :label="t('finance.categories.expense')" /><el-option value="income" :label="t('finance.categories.income')" /></el-select></label><label>{{ t('finance.categories.mainCategory') }}<el-select v-model="form.parentCategoryId" filterable><el-option value="" :label="t('finance.categories.noParent')" /><el-option v-for="category in parents" :key="category.id" :value="category.id" :label="category.name" /></el-select></label><div class="form-actions"><el-button v-if="editing" @click="reset">{{ t('finance.transactions.cancel') }}</el-button><el-button type="primary" native-type="submit" :loading="busy">{{ editing ? t('finance.categories.edit') : t('finance.categories.submit') }}</el-button></div></form></section>
    <p v-else class="muted">{{ t('sharing.ownerOnlyCategories') }}</p>
  </div></div>
  <ActionConfirmationDialog
    v-if="isOwner && confirmation"
    v-model="confirmationOpen"
    :action="confirmation"
    @confirm="confirmAction"
  />
</template>

<style scoped>
.categories-page {
  display: grid;
  gap: 20px;
}

.categories-hero {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 16px;
  padding: 25px 27px;
  border: 1px solid var(--color-border);
  border-radius: 20px;
  background: linear-gradient(135deg,var(--color-surface),var(--color-page));
}

.categories-hero h2 {
  margin: 0;
}

.categories-hero p:not(.section-kicker) {
  margin: 8px 0 0;
  color: var(--color-muted);
}

.categories-hero>span {
  border-radius: 999px;
  padding: 8px 11px;
  background: var(--color-selected);
  color: var(--color-on-selected);
  font-size: 12px;
  font-weight: 800;
}

.section-kicker {
  margin: 0 0 6px;
  color: var(--color-link);
  font-size: 11px;
  font-weight: 800;
  letter-spacing: .12em;
}

.categories-grid {
  display: grid;
  grid-template-columns: minmax(0,1.3fr) minmax(310px,.7fr);
  gap: 18px;
}

.category-filters {
  display: grid;
  grid-template-columns: minmax(0, 1fr) clamp(112px, 30%, 144px);
  gap: 8px;
  margin-top: 18px;
}

.category-tree {
  display: grid;
  gap: 12px;
  margin-top: 14px;
}

.category-group {
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 14px;
}

.category-group.expense {
  border-left: 4px solid var(--color-expense);
}

.category-group.income {
  border-left: 4px solid var(--color-income);
}

.category-main {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 15px;
  padding: 15px 16px;
  background: var(--color-page);
}

.category-main strong, .category-main small {
  display: block;
}

.category-main small {
  margin-top: 3px;
  color: var(--color-muted);
  font-size: 11px;
}

.category-group ul {
  display: grid;
  gap: 8px;
  margin: 0;
  padding: 12px 16px;
  list-style: none;
}

.category-group li {
  display: flex;
  gap: 9px;
  align-items: center;
  color: var(--color-muted);
  font-size: 13px;
}

.category-group li span {
  margin-right: auto;
}

.category-group li i {
  font-style: normal;
  color: var(--color-link);
}

.form-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
}

@media(max-width:800px) {
  .categories-grid {
    grid-template-columns: 1fr;
  }

  .categories-hero {
    align-items: flex-start;
    flex-direction: column;
    padding: 21px;
  }
}
</style>
