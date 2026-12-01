<script setup lang="ts">
import { Ellipsis } from '@lucide/vue'
import { ElDropdown, ElDropdownItem, ElDropdownMenu } from 'element-plus'
import { t } from '@/shared/i18n/index'

interface RowAction {
  label: string
  run: () => void
  danger?: boolean
}

defineProps<{
  rowName: string
  actions: RowAction[]
  disabled?: boolean
}>()
</script>

<template>
  <ElDropdown trigger="click" placement="bottom-end" :disabled="disabled" @command="actions[$event]?.run()">
    <button type="button" class="row-actions-trigger" :aria-label="t('app.rowActions', { name: rowName })" :disabled="disabled">
      <Ellipsis :size="18" aria-hidden="true" />
    </button>
    <template #dropdown>
      <ElDropdownMenu>
        <ElDropdownItem
          v-for="(action, index) in actions"
          :key="action.label"
          :command="index"
          :class="{ 'row-action-danger': action.danger }"
        >
          {{ action.label }}
        </ElDropdownItem>
      </ElDropdownMenu>
    </template>
  </ElDropdown>
</template>

<style scoped>
.row-actions-trigger {
  display: grid;
  flex: none;
  place-items: center;
  width: 32px;
  height: 32px;
  padding: 0;
  border: 0;
  border-radius: 7px;
  background: transparent;
  color: var(--el-text-color-regular);
  cursor: pointer;
}
.row-actions-trigger:enabled:hover,
.row-actions-trigger[aria-expanded='true'] {
  background: var(--el-fill-color);
  color: var(--el-text-color-primary);
}
.row-actions-trigger:focus-visible {
  outline: 2px solid var(--el-color-primary);
  outline-offset: 2px;
}
.row-actions-trigger:disabled {
  cursor: not-allowed;
  opacity: .5;
}
.row-action-danger {
  --el-dropdown-menuItem-hover-fill: var(--el-color-danger-light-9);
  --el-dropdown-menuItem-hover-color: var(--el-color-danger-dark-2);
  color: var(--el-color-danger-dark-2);
}
</style>
