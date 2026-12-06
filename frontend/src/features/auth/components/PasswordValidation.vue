<script setup lang="ts">
import { t } from '@/shared/i18n/index'

defineProps<{ messages: string[] }>()
</script>

<template>
  <div class="notice" role="alert">
    <strong>{{ t('auth.passwordInvalid') }}</strong>
    <ul class="password-requirements">
      <li v-for="message in messages" :key="message">{{ message }}</li>
    </ul>
  </div>
</template>

<style scoped>
.password-requirements { margin: 4px 0 0; padding-inline-start: 22px; }
</style>
