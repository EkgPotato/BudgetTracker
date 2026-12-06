<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { api, apiErrorMessage } from '@/shared/api/client'
import { useSessionStore } from '@/shared/stores/session'
import type { AccountType } from '@/shared/api/types'
import BrandLogo from '@/app/components/BrandLogo.vue'
import LanguageSelector from '@/app/components/LanguageSelector.vue'
import { t } from '@/shared/i18n/index'
import { authReturnPath } from '@/features/wallet/lib/walletInvitation'
import InfoTooltip from '@/shared/ui/InfoTooltip.vue'

const session = useSessionStore()
const router = useRouter()
const route = useRoute()
const displayName = ref(session.user?.displayName ?? '')
const spaceName = ref('My budget')
const accountName = ref('Main account')
const type = ref<AccountType>('bank')
const openingBalance = ref(0)
const error = ref('')
const busy = ref(false)

async function finish() {
  error.value = ''
  busy.value = true
  try {
    const user = await api.completeOnboarding({
      displayName: displayName.value,
      budgetSpaceName: spaceName.value,
      accountName: accountName.value,
      accountType: type.value,
      openingBalance: openingBalance.value,
    })
    session.updateUser(user)
    await router.push(authReturnPath(route.query.redirect))
  } catch (caughtError: unknown) {
    error.value = apiErrorMessage(caughtError, t('onboarding.saveFailed'))
  } finally { busy.value = false }
}
</script>
<template>
  <div class="onboarding-shell">
    <section class="onboarding-card">
      <div class="onboarding-language"><LanguageSelector /></div>
      <BrandLogo class="auth-logo" />
      <h1>{{ t('onboarding.title') }}</h1>
      <p class="muted">{{ t('onboarding.description') }}</p>
      <form @submit.prevent="finish">
        <label>{{ t('onboarding.displayName') }}<el-input v-model.trim="displayName" required :placeholder="t('onboarding.displayNamePlaceholder')" /></label>
        <div class="onboarding-field">
          <div class="field-heading">
            <label for="setup-budget">{{ t('onboarding.spaceName') }}</label>
            <InfoTooltip :label="t('onboarding.spaceNameHelpLabel')" :text="t('onboarding.spaceNameHelp')" />
          </div>
          <el-input id="setup-budget" v-model.trim="spaceName" required :placeholder="t('onboarding.spaceNamePlaceholder')" />
        </div>
        <div class="onboarding-field">
          <div class="field-heading">
            <label for="setup-account">{{ t('onboarding.accountName') }}</label>
            <InfoTooltip :label="t('onboarding.accountNameHelpLabel')" :text="t('onboarding.accountNameHelp')" />
          </div>
          <el-input id="setup-account" v-model.trim="accountName" required :placeholder="t('onboarding.accountNamePlaceholder')" />
        </div>
        <div class="form-grid">
          <div class="onboarding-field">
            <div class="field-heading">
              <label for="setup-account-type">{{ t('onboarding.accountType') }}</label>
              <InfoTooltip :label="t('onboarding.accountTypeHelpLabel')" :text="t('onboarding.accountTypeHelp')" />
            </div>
            <el-select id="setup-account-type" v-model="type">
              <el-option value="bank" :label="t('onboarding.bank')" />
              <el-option value="savings" :label="t('onboarding.savings')" />
            </el-select>
          </div>
          <div class="onboarding-field">
            <div class="field-heading">
              <label for="setup-opening-balance">{{ t('onboarding.openingBalance') }}</label>
              <InfoTooltip :label="t('onboarding.openingBalanceHelpLabel')" :text="t('onboarding.openingBalanceHelp')" />
            </div>
            <el-input-number id="setup-opening-balance" v-model="openingBalance" :min="0" :step="0.01" :precision="2" controls-position="right" />
          </div>
        </div>
        <p v-if="error" class="notice" role="alert">{{ error }}</p>
        <el-button type="primary" native-type="submit" :loading="busy">{{ busy ? t('onboarding.saving') : t('onboarding.finish') }}</el-button>
      </form>
    </section>
  </div>
</template>
<style scoped>
.onboarding-shell {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 24px;
  background: var(--color-page);
}

.onboarding-card {
  position: relative;
  width: min(100%,560px);
  padding: 36px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: 18px;
  box-shadow: var(--shadow-dialog);
}

.onboarding-language {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-bottom: 18px;
}

.onboarding-card h1 {
  margin-top: 9px;
}

.form-grid {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 13px;
}

.form-grid .el-input-number {
  width: 100%;
}

.onboarding-field {
  display: grid;
  gap: 4px;
}

.field-heading {
  display: flex;
  align-items: center;
  gap: 4px;
}

.onboarding-card form {
  margin-top: 24px;
}

.onboarding-card form>.el-button {
  justify-self: start;
}

@media(max-width:500px) {
  .onboarding-card {
    padding: 25px;
  }

  .form-grid {
    grid-template-columns: 1fr;
  }
}
</style>
