<script setup lang="ts">
import type { Component } from 'vue'
import { ElDialog } from 'element-plus'

const open = defineModel<boolean>({ required: true })
withDefaults(defineProps<{
  title: string
  description: string
  icon: Component
  width?: string
  busy?: boolean
}>(), { width: 'min(620px, 92vw)', busy: false })
</script>

<template>
  <ElDialog
    v-model="open"
    class="app-dialog"
    :title="title"
    :width="width"
    :close-on-click-modal="!busy"
    :close-on-press-escape="!busy"
    :show-close="!busy"
    align-center
    destroy-on-close
  >
    <template #header>
      <div class="app-dialog-heading">
        <span class="app-dialog-icon" aria-hidden="true"><component :is="icon" :size="20" /></span>
        <div>
          <h2>{{ title }}</h2>
          <p>{{ description }}</p>
        </div>
      </div>
    </template>
    <slot />
    <template v-if="$slots.footer" #footer><slot name="footer" /></template>
  </ElDialog>
</template>

<style>
.app-dialog > .el-dialog__header {
  display: block;
  margin-bottom: 0;
}

.app-dialog-heading {
  display: flex;
  align-items: flex-start;
  gap: 11px;
}

.app-dialog-icon {
  display: grid;
  flex: 0 0 36px;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  background: #e4edff;
  color: #2854ae;
}

.app-dialog-heading h2 {
  margin: 0;
  color: var(--el-text-color-primary);
  font-size: 18px;
  font-weight: 700;
  line-height: 1.3;
}

.app-dialog-heading p {
  margin: 3px 0 0;
  color: var(--el-text-color-regular);
  font-size: 13px;
  line-height: 1.45;
}

.app-dialog-form { margin: 0; }

.app-dialog-actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 8px;
}

.app-dialog-form > .app-dialog-actions { margin-top: 8px; }
.app-dialog-actions > .el-button + .el-button { margin-left: 0; }

html.dark .app-dialog-icon {
  background: #263c5c;
  color: #9dbbff;
}
</style>
