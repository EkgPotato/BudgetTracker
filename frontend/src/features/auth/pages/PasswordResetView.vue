<script setup lang="ts">
import { ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import BrandLogo from '@/app/components/BrandLogo.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import PasswordValidation from '../components/PasswordValidation.vue'
import { passwordValidationMessages } from '../lib/passwordValidation'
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
const checking = ref(false)
const maskedEmail = ref('')
const passwordErrors = ref<string[]>([])

watch(() => route.fullPath, async path => {
  if (route.name !== 'reset-password' || !path.includes('#')) return
  const fragment = new URLSearchParams(path.split('#')[1])
  const userId = fragment.get('resetUserId')
  const token = fragment.get('resetToken')?.replace(/\.$/, '')
  const link = userId && token ? { userId, token } : undefined
  recovery.value = link
  error.value = ''
  maskedEmail.value = ''
  passwordErrors.value = []
  checking.value = Boolean(link)
  void router.replace({ name: 'reset-password' })
  if (!link) return
  try {
    const result = await api.passwordResetLink(link.userId, link.token)
    if (recovery.value?.token === link.token) maskedEmail.value = result.maskedEmail
  } catch (caught: unknown) {
    if (recovery.value?.token === link.token) error.value = apiErrorMessage(caught, t('auth.resetLinkInvalid'))
  } finally {
    if (recovery.value?.token === link.token) checking.value = false
  }
}, { immediate: true })

async function submit(): Promise<void> {
  if (!recovery.value || !maskedEmail.value || busy.value) return
  passwordErrors.value = []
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
    passwordErrors.value = passwordValidationMessages(caught)
    if (!passwordErrors.value.length) error.value = apiErrorMessage(caught, t('auth.operationFailed'))
  } finally { busy.value = false }
}
</script>

<template>
  <div class="reset-shell">
    <section class="panel reset-card">
      <div class="reset-language"><LanguageSelector /></div>
      <BrandLogo class="auth-logo" />
      <header class="reset-heading">
        <h1>{{ t('auth.resetPassword') }}</h1>
        <p v-if="maskedEmail" class="reset-account">{{ t('auth.resetAccount', { email: maskedEmail }) }}</p>
      </header>
      <p v-if="checking" role="status">{{ t('auth.pleaseWait') }}</p>
      <form v-if="maskedEmail" @submit.prevent="submit">
        <label>{{ t('profile.newPassword') }}<el-input v-model="password" type="password" autocomplete="new-password" required show-password /></label>
        <label>{{ t('profile.confirmNewPassword') }}<el-input v-model="confirmation" type="password" autocomplete="new-password" required show-password /></label>
        <p v-if="error" class="notice" role="alert">{{ error }}</p>
        <PasswordValidation v-if="passwordErrors.length" :messages="passwordErrors" />
        <el-button type="primary" native-type="submit" :loading="busy">{{ t('auth.resetPassword') }}</el-button>
      </form>
      <p v-else-if="!checking" class="notice" role="alert">{{ error || t('auth.resetLinkInvalid') }}</p>
      <RouterLink v-slot="{ href, navigate }" to="/auth" custom>
        <el-button tag="a" class="reset-back" :href="href" @click="navigate">{{ t('auth.backToSignIn') }}</el-button>
      </RouterLink>
    </section>
  </div>
</template>

<style scoped>
.reset-shell { min-height: 100vh; display: grid; place-items: center; padding: 24px; }
.reset-card { width: min(100%, 420px); display: grid; gap: 12px; padding: 32px; }
.reset-language { justify-self: end; }
.reset-card .auth-logo { margin: 0 auto; }
.reset-heading { display: grid; gap: 6px; }
.reset-card h1, .reset-card p { margin: 0; }
.reset-heading h1 { font-size: 27px; }
.reset-card form, .reset-card label { display: grid; gap: 12px; }
.reset-card form { margin: 0; }
.reset-card label { gap: 6px; }
.reset-card form .el-button { justify-self: start; }
.reset-account { color: var(--color-success); font-size: 13px; overflow-wrap: anywhere; }
.reset-back { justify-self: start; text-decoration: none; }
</style>
