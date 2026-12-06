<script setup lang="ts">
import { ref } from 'vue'
import { ElTooltip } from 'element-plus'
import { CircleHelp, FileText } from '@lucide/vue'

defineProps<{ label: string; text: string; icon?: 'description' }>()
const visible = ref(false)

function show(event: MouseEvent): void {
  const button = event.currentTarget as HTMLButtonElement
  button.focus({ preventScroll: true })
  visible.value = true
}
</script>

<template>
  <ElTooltip v-model:visible="visible" :trigger="['hover', 'focus']" :trigger-keys="[]" :hide-after="100">
    <template #content>
      <span class="info-tooltip-content">{{ text }}</span>
    </template>
    <button class="info-tooltip-button" type="button" :aria-label="label" @click.stop="show" @keydown.esc.stop="visible = false">
      <FileText v-if="icon === 'description'" :size="16" aria-hidden="true" />
      <CircleHelp v-else :size="16" aria-hidden="true" />
    </button>
  </ElTooltip>
</template>

<style scoped>
.info-tooltip-button {
  display: inline-grid;
  place-items: center;
  flex: none;
  width: 28px;
  height: 28px;
  padding: 0;
  border: 0;
  border-radius: 6px;
  background: transparent;
  color: var(--color-muted);
  cursor: pointer;
  vertical-align: middle;
}

.info-tooltip-button:hover, .info-tooltip-button:focus-visible {
  color: var(--color-link);
  background: var(--color-selected);
}

.info-tooltip-content {
  display: block;
  max-width: min(320px, calc(100vw - 32px));
  white-space: pre-wrap;
  overflow-wrap: anywhere;
}
</style>
