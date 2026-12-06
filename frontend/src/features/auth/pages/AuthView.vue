<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { api, apiErrorMessage } from '@/shared/api/client'
import BrandLogo from '@/app/components/BrandLogo.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import PasswordValidation from '../components/PasswordValidation.vue'
import { passwordValidationMessages } from '../lib/passwordValidation'
import { useSessionStore } from '@/shared/stores/session'
import { t } from '@/shared/i18n/index'
import { readEmailConfirmation } from '@/features/auth/lib/emailConfirmation'
import { authReturnPath, walletInvitation } from '@/features/wallet/lib/walletInvitation'
import '@/shared/i18n/locales/sessionRecovery'

const register = ref(false)
const recover = ref(false)
const email = ref('')
const confirmEmail = ref('')
const password = ref('')
const confirm = ref('')
const message = ref('')
const error = ref('')
const passwordErrors = ref<string[]>([])
const busy = ref(false)
const router = useRouter()
const route = useRoute()
const session = useSessionStore()
const hasInvitation = computed(() => route.query.redirect === '/wallet-invitation' || Boolean(walletInvitation()))
const heading = computed(() => t(recover.value ? 'auth.forgotPassword' : register.value ? 'auth.registerHeading' : 'auth.loginHeading'))
const signedInConfirmation = computed(() => Boolean(session.user) &&
  (Boolean(readEmailConfirmation(route)) || route.query.confirmation === 'done'))
const reasonMessage = computed(() => {
  const keys: Record<string, string> = {
    expired: 'auth.sessionExpired',
    passwordChanged: 'auth.passwordChangedSignIn',
    emailVerificationSent: 'auth.emailVerificationSent',
    passwordReset: 'auth.passwordResetDone',
  }
  const reason = typeof route.query.reason === 'string' ? route.query.reason : ''
  return keys[reason] ? t(keys[reason]) : ''
})

watch(() => route.fullPath, async () => {
  const confirmation = readEmailConfirmation(route)
  if (!confirmation) return
  const { userId, token, newEmail } = confirmation
  register.value = false
  recover.value = false
  busy.value = true
  error.value = ''
  message.value = ''
  const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : undefined
  await router.replace({ path: '/auth', query: { redirect, confirmation: 'done' } })
  try {
    await api.confirmEmail(userId, token, newEmail)
    if (newEmail && session.user?.id === userId) session.publish(null)
    message.value = t(newEmail ? 'auth.emailChanged' : 'auth.confirmed')
  } catch (caughtError: unknown) {
    error.value = apiErrorMessage(caughtError, t('auth.confirmFailed'))
  } finally {
    busy.value = false
  }
}, { immediate: true })

function switchMode(value: boolean, passwordRecovery = false): void {
  register.value = value
  recover.value = passwordRecovery
  password.value = ''
  confirm.value = ''
  error.value = ''
  message.value = ''
  passwordErrors.value = []
}

async function submit(): Promise<void> {
  if (busy.value) return
  error.value = ''
  message.value = ''
  passwordErrors.value = []
  if (register.value && email.value.toLocaleLowerCase() !== confirmEmail.value.toLocaleLowerCase()) { error.value = t('auth.emailMismatch'); return }
  if (register.value && password.value !== confirm.value) { error.value = t('auth.passwordMismatch'); return }
  busy.value = true
  try {
    if (recover.value) {
      await api.forgotPassword(email.value)
      message.value = t('auth.passwordResetSent')
    } else if (register.value) {
      await api.register(email.value, password.value)
      message.value = t('auth.registrationSent')
    } else {
      const user = await api.login(email.value, password.value)
      session.publish(user)
      await router.push(authReturnPath(route.query.redirect))
    }
  } catch (caughtError: unknown) {
    passwordErrors.value = register.value ? passwordValidationMessages(caughtError) : []
    if (!passwordErrors.value.length) error.value = apiErrorMessage(caughtError, t('auth.operationFailed'))
  } finally { busy.value = false }
}
</script>

<template>
  <div class="auth-shell">
    <section class="auth-card">
      <div class="auth-language"><LanguageSelector /></div>
      <BrandLogo class="auth-logo" />
      <p class="auth-tagline muted">{{ t('auth.tagline') }}</p>
      <template v-if="signedInConfirmation">
        <p v-if="busy" class="muted" role="status">{{ t('auth.pleaseWait') }}</p>
        <p v-else-if="error" class="notice" role="alert">{{ error }}</p>
        <p v-else-if="message" class="success" role="status">{{ message }}</p>
        <p v-else-if="reasonMessage" class="success" role="status">{{ reasonMessage }}</p>
        <RouterLink v-if="!busy" class="button primary" :to="authReturnPath(route.query.redirect)">{{ t('onboarding.finish') }}</RouterLink>
      </template>
      <template v-else>
        <div class="auth-tabs">
          <el-button :type="!register && !recover ? 'primary' : 'default'" :disabled="busy" @click="switchMode(false)">{{ t('auth.signIn') }}</el-button>
          <el-button :type="register ? 'primary' : 'default'" :disabled="busy" @click="switchMode(true)">{{ t('auth.register') }}</el-button>
        </div>
        <Transition name="form" mode="out-in">
          <div :key="recover ? 'recover' : register ? 'register' : 'login'">
            <h1>{{ heading }}</h1>
            <p v-if="register" class="muted">{{ t('auth.registerDescription') }}</p>
            <p v-if="hasInvitation" class="muted">{{ t('sharing.signInPrompt') }}</p>
            <p v-if="reasonMessage && !register" class="notice" role="status">{{ reasonMessage }}</p>
            <form @submit.prevent="submit">
              <label>{{ t('auth.email') }}<el-input v-model.trim="email" type="email" required :placeholder="t('auth.emailPlaceholder')" /></label>
              <label v-if="register">{{ t('auth.confirmEmail') }}<el-input v-model.trim="confirmEmail" type="email" required :placeholder="t('auth.emailPlaceholder')" /></label>
              <label v-if="!recover">{{ t('auth.password') }}<el-input v-model="password" type="password" required :placeholder="t('auth.passwordPlaceholder')" :autocomplete="register ? 'new-password' : 'current-password'" show-password /></label>
              <label v-if="register">{{ t('auth.confirmPassword') }}<el-input v-model="confirm" type="password" required show-password /></label>
              <p v-if="error" class="notice" role="alert">{{ error }}</p>
              <PasswordValidation v-if="passwordErrors.length" :messages="passwordErrors" />
              <p v-if="message" class="success" role="status">{{ message }}</p>
              <el-button type="primary" native-type="submit" :loading="busy">{{ t(recover ? 'auth.sendResetLink' : register ? 'auth.register' : 'auth.signIn') }}</el-button>
              <el-button v-if="!register && !recover" native-type="button" :disabled="busy" @click="switchMode(false, true)">{{ t('auth.forgotPassword') }}</el-button>
            </form>
          </div>
        </Transition>
      </template>
    </section>
  </div>
</template>

<style scoped>
.auth-shell {
  min-height: 100vh;
  display: grid;
  place-items: center;
  background: var(--color-page);
  padding: 24px;
}

.auth-card {
  position: relative;
  width: min(100%,420px);
  background: var(--color-surface);
  padding: 32px;
  border-radius: 10px;
  box-shadow: var(--shadow-dialog);
}

.auth-language {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-bottom: 18px;
}

.auth-logo {
  margin-bottom: 12px;
}

.auth-tagline {
  margin: 0 0 24px;
  text-align: center;
}

.auth-tabs {
  display: flex;
  gap: 8px;
  margin-bottom: 24px;
}

.auth-tabs .el-button {
  flex: 1;
  margin: 0;
}

.auth-card h1 {
  font-size: 27px;
  margin-bottom: 8px;
}

.auth-card label {
  display: grid;
  gap: 6px;
  font-size: 12px;
  font-weight: 700;
  color: var(--color-muted);
}

.auth-card form {
  display: grid;
  gap: 14px;
  margin-top: 22px;
}

.auth-card form > .el-button {
  justify-self: start;
  margin-inline-start: 0;
}

.notice {
  margin: 0;
}

.success {
  margin: 0;
  color: var(--color-success);
  font-size: 13px;
}

.form-enter-active, .form-leave-active {
  transition: opacity .22s ease,transform .2s;
}

.form-enter-from {
  opacity: 0;
  transform: translateX(14px);
}

.form-leave-to {
  opacity: 0;
  transform: translateX(-14px);
}
</style>
