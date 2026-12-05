<script setup lang="ts">
import { ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import BrandLogo from '@/app/components/BrandLogo.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import { api, apiErrorMessage } from '@/shared/api/client'
import { t } from '@/shared/i18n/index'
import { useSessionStore } from '@/shared/stores/session'
import '@/shared/i18n/locales/sessionRecovery'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
const recovery = ref<{ userId: string; token: string }>()
const password = ref('')
const confirmation = ref('')
const error = ref('')
const busy = ref(false)

watch(() => route.fullPath, path => {
  if (route.name !== 'reset-password' || !path.includes('#')) return
  const fragment = new URLSearchParams(path.split('#')[1])
  const userId = fragment.get('resetUserId')
  const token = fragment.get('resetToken')
  recovery.value = userId && token ? { userId, token } : undefined
  error.value = ''
  void router.replace({ name: 'reset-password' })
}, { immediate: true })

async function submit(): Promise<void> {
  if (!recovery.value || busy.value) return
  if (password.value !== confirmation.value) {
    error.value = t('auth.passwordMismatch')
    return
  }
  const { userId, token } = recovery.value
  busy.value = true
  error.value = ''
  try {
    await api.resetPassword(userId, token, password.value)
    if (session.user?.id === userId) session.publish(null)
    await router.replace({ path: '/auth', query: { reason: 'passwordReset', confirmation: session.user ? 'done' : undefined } })
  } catch (caught: unknown) {
    error.value = apiErrorMessage(caught, t('auth.operationFailed'))
  } finally { busy.value = false }
}
</script>

<template>
  <div class="reset-shell">
    <section class="panel reset-card">
      <div class="reset-language"><LanguageSelector /></div>
      <BrandLogo />
      <h1>{{ t('auth.resetPassword') }}</h1>
      <form v-if="recovery" @submit.prevent="submit">
        <label>{{ t('profile.newPassword') }}<el-input v-model="password" type="password" minlength="8" autocomplete="new-password" required show-password /></label>
        <label>{{ t('profile.confirmNewPassword') }}<el-input v-model="confirmation" type="password" minlength="8" autocomplete="new-password" required show-password /></label>
        <p v-if="error" class="notice" role="alert">{{ error }}</p>
        <el-button type="primary" native-type="submit" :loading="busy">{{ t('auth.resetPassword') }}</el-button>
      </form>
      <p v-else class="notice" role="alert">{{ t('auth.resetLinkInvalid') }}</p>
      <RouterLink to="/auth">{{ t('auth.backToSignIn') }}</RouterLink>
    </section>
  </div>
</template>

<style scoped>
.reset-shell { min-height: 100vh; display: grid; place-items: center; padding: 24px; }
.reset-card { width: min(100%, 420px); display: grid; gap: 16px; padding: 32px; }
.reset-language { justify-self: end; }
.reset-card h1, .reset-card p { margin: 0; }
.reset-card form, .reset-card label { display: grid; gap: 12px; }
.reset-card label { gap: 6px; }
.reset-card form .el-button { justify-self: start; }
</style>
