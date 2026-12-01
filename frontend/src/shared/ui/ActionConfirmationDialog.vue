<script setup lang="ts">
import { TriangleAlert } from '@lucide/vue'
import { ElButton } from 'element-plus'
import { t } from '@/shared/i18n/index'
import type { ActionConfirmation } from '@/shared/composables/useActionConfirmation'
import AppDialog from './AppDialog.vue'

const open = defineModel<boolean>({ required: true })
defineProps<{ action: ActionConfirmation }>()
defineEmits<{ confirm: [] }>()
</script>

<template>
  <AppDialog
    v-model="open"
    :title="action.title"
    :description="action.description"
    :icon="TriangleAlert"
    width="min(430px, 92vw)"
  >
    <strong>{{ action.subject }}</strong>
    <template #footer>
      <div class="app-dialog-actions">
        <ElButton @click="open = false">{{ t('finance.transactions.cancel') }}</ElButton>
        <ElButton type="danger" @click="$emit('confirm')">{{ action.confirmLabel }}</ElButton>
      </div>
    </template>
  </AppDialog>
</template>
