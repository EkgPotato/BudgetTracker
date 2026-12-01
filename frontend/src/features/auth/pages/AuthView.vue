<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ApiError, api, apiErrorMessage } from '@/shared/api/client'
import BrandLogo from '@/app/components/BrandLogo.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import { useSessionStore } from '@/shared/stores/session'
import { t } from '@/shared/i18n/index'
import { authReturnPath, walletInvitation } from '@/features/wallet/lib/walletInvitation'

const register = ref(false)
const email = ref('')
const confirmEmail = ref('')
const password = ref('')
const confirm = ref('')
const message = ref('')
const error = ref('')
const busy = ref(false)
const router = useRouter()
const route = useRoute()
const session = useSessionStore()
const hasInvitation = computed(() => route.query.redirect === '/zaproszenie' || Boolean(walletInvitation()))
const heading = computed(() => t(register.value ? 'auth.registerHeading' : 'auth.loginHeading'))
const reasonMessage = computed(() => {
  const keys: Record<string, string> = {
    expired: 'auth.sessionExpired',
    passwordChanged: 'auth.passwordChangedSignIn',
    emailVerificationSent: 'auth.emailVerificationSent',
  }
  const reason = typeof route.query.reason === 'string' ? route.query.reason : ''
  return keys[reason] ? t(keys[reason]) : ''
})

onMounted(async () => {
  const userId = typeof route.query.confirmUserId === 'string' ? route.query.confirmUserId : ''
  const token = typeof route.query.confirmToken === 'string' ? route.query.confirmToken : ''
  if (!userId || !token) return
  register.value = false
  try {
    await api.confirmEmail(userId, token)
    message.value = t('auth.confirmed')
  } catch (caughtError: unknown) {
    error.value = apiErrorMessage(caughtError, t('auth.confirmFailed'))
  } finally {
    // A confirmation token is single-use. Remove it from the address bar so a
    // browser refresh cannot accidentally submit an already-used token again.
    await router.replace({ path: '/auth', query: typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {} })
  }
})

function switchMode(value: boolean): void { register.value = value; error.value = ''; message.value = '' }

async function submit(): Promise<void> {
  error.value = ''
  message.value = ''
  if (register.value && email.value.toLocaleLowerCase() !== confirmEmail.value.toLocaleLowerCase()) { error.value = t('auth.emailMismatch'); return }
  if (register.value && password.value !== confirm.value) { error.value = t('auth.passwordMismatch'); return }
  busy.value = true
  try {
    if (register.value) { await api.register(email.value, password.value); message.value = t('auth.registrationSent') }
    else { const result = await api.login(email.value, password.value); session.save(result); await router.push(authReturnPath(route.query.redirect)) }
  } catch (caughtError: unknown) {
    error.value = caughtError instanceof ApiError && caughtError.status === 403 ? t('auth.emailUnconfirmed') : apiErrorMessage(caughtError, t('auth.operationFailed'))
  } finally { busy.value = false }
}
</script>

<template>
  <div class="auth-shell">
    <section class="auth-card">
      <div class="auth-language"><LanguageSelector /></div>
      <BrandLogo class="auth-logo" />
      <p class="auth-tagline muted">{{ t('auth.tagline') }}</p>
      <div class="auth-tabs">
        <el-button :type="!register ? 'primary' : 'default'" @click="switchMode(false)">{{ t('auth.signIn') }}</el-button>
        <el-button :type="register ? 'primary' : 'default'" @click="switchMode(true)">{{ t('auth.register') }}</el-button>
      </div>
      <Transition name="form" mode="out-in">
        <div :key="register ? 'register' : 'login'">
          <h1>{{ heading }}</h1>
          <p v-if="register" class="muted">{{ t('auth.registerDescription') }}</p>
          <p v-if="hasInvitation" class="muted">{{ t('sharing.signInPrompt') }}</p>
          <p v-if="reasonMessage && !register" class="notice" role="status">{{ reasonMessage }}</p>
          <form @submit.prevent="submit">
            <label>{{ t('auth.email') }}<el-input v-model.trim="email" type="email" required :placeholder="t('auth.emailPlaceholder')" /></label>
            <label v-if="register">{{ t('auth.confirmEmail') }}<el-input v-model.trim="confirmEmail" type="email" required :placeholder="t('auth.emailPlaceholder')" /></label>
            <label>{{ t('auth.password') }}<el-input v-model="password" type="password" minlength="8" required :placeholder="t('auth.passwordPlaceholder')" show-password /></label>
            <label v-if="register">{{ t('auth.confirmPassword') }}<el-input v-model="confirm" type="password" required show-password /></label>
            <p v-if="error" class="notice" role="alert">{{ error }}</p>
            <p v-if="message" class="success" role="status">{{ message }}</p>
            <el-button type="primary" native-type="submit" :loading="busy">{{ busy ? t('auth.pleaseWait') : t(register ? 'auth.register' : 'auth.signIn') }}</el-button>
          </form>
        </div>
      </Transition>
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

.auth-card form>.el-button {
  justify-self: start;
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
