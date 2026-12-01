<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { api, apiErrorMessage } from '@/shared/api/client'
import { useSessionStore } from '@/shared/stores/session'
import { useBudgetSpace } from '../stores/budgetSpace'
import { t } from '@/shared/i18n/index'
import { clearWalletInvitation, walletInvitation } from '../lib/walletInvitation'

const session = useSessionStore()
const router = useRouter()
const { refresh, select } = useBudgetSpace()
const token = computed(walletInvitation)
const busy = ref(false)
const error = ref('')

async function accept(): Promise<void> {
  const pending = token.value
  if (!pending || busy.value) return
  const requestToken = session.getToken()
  busy.value = true
  error.value = ''
  try {
    const { budgetSpaceId } = await api.acceptInvite(pending)
    clearWalletInvitation(pending)
    if (session.getToken() !== requestToken) return
    await refresh().catch(() => undefined)
    if (session.getToken() !== requestToken) return
    select(budgetSpaceId)
    await router.replace('/')
  } catch (caught: unknown) {
    error.value = apiErrorMessage(caught, t('auth.operationFailed'))
  } finally { busy.value = false }
}

function dismiss(): void {
  if (token.value) clearWalletInvitation(token.value)
  void router.replace('/')
}

function switchAccount(): void {
  session.clear()
  void router.replace({ path: '/auth', query: { redirect: '/zaproszenie' } })
}
watch(token, () => { error.value = '' })
</script>

<template>
  <section class="panel invitation-panel" :aria-label="t('sharing.invitationTitle')">
    <template v-if="token">
      <p>{{ t('sharing.invitationPrompt') }}</p>
      <p class="muted">{{ t('sharing.signedInAs', { email: session.user?.email ?? '' }) }}</p>
      <p v-if="error" class="notice" role="alert">{{ error }}</p>
      <div class="invitation-actions">
        <el-button type="primary" :loading="busy" @click="accept">{{ t('sharing.accept') }}</el-button>
        <el-button :disabled="busy" @click="switchAccount">{{ t('sharing.switchAccount') }}</el-button>
        <el-button text :disabled="busy" @click="dismiss">{{ t('sharing.dismiss') }}</el-button>
      </div>
    </template>
    <template v-else>
      <p>{{ t('sharing.noInvitation') }}</p>
      <el-button @click="dismiss">{{ t('sharing.dismiss') }}</el-button>
    </template>
  </section>
</template>

<style scoped>
.invitation-panel { max-width: 640px; }
.invitation-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.invitation-actions .el-button + .el-button { margin-left: 0; }
</style>
