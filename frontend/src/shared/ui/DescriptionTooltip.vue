<script setup lang="ts">
import { computed } from 'vue'
import { t } from '@/shared/i18n/index'
import InfoTooltip from './InfoTooltip.vue'

const props = defineProps<{ description?: string | null }>()
const text = computed(() => props.description?.trim())
</script>

<template>
  <InfoTooltip v-if="text" icon="description" :label="t('finance.transactions.description')" :text="text" />
</template>
