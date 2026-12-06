<script setup lang="ts">
import { ref, watch } from 'vue'
import { RouterLink, useRouter } from 'vue-router'
import { api, ApiError, apiErrorMessage } from '@/shared/api/client'
import type { ReceivedBudgetSpaceInvitation } from '@/shared/api/types'
import { formatDate, t } from '@/shared/i18n/index'
import { useSessionStore } from '@/shared/stores/session'
import { useBudgetSpace } from '../stores/budgetSpace'

const session = useSessionStore()
const router = useRouter()
const { refresh, select } = useBudgetSpace()
const invitations = ref<ReceivedBudgetSpaceInvitation[]>([])
const loading = ref(false)
const accepting = ref('')
const error = ref('')
const accepted = ref('')

async function load(): Promise<void> {
  const revision = session.revision()
  loading.value = true
  error.value = ''
  try {
    const result = await api.receivedInvites()
    if (session.revision() === revision) invitations.value = result
  } catch (caught: unknown) {
    if (session.revision() === revision) error.value = apiErrorMessage(caught, t('sharing.receivedLoadFailed'))
  } finally {
    if (session.revision() === revision) loading.value = false
  }
}

async function accept(invitation: ReceivedBudgetSpaceInvitation): Promise<void> {
  if (accepting.value) return
  const revision = session.revision()
  accepting.value = invitation.id
  error.value = ''
  try {
    const { budgetSpaceId } = await api.acceptReceivedInvite(invitation.id)
    if (session.revision() !== revision) return
    invitations.value = invitations.value.filter(item => item.id !== invitation.id)
    accepted.value = invitation.budgetSpaceName
    await refresh().catch(() => undefined)
    if (session.revision() !== revision) return
    select(budgetSpaceId)
    if (session.user?.onboardingCompleted) await router.push('/')
  } catch (caught: unknown) {
    if (session.revision() !== revision) return
    if (caught instanceof ApiError && [404, 410].includes(caught.status))
      invitations.value = invitations.value.filter(item => item.id !== invitation.id)
    error.value = apiErrorMessage(caught, t('auth.operationFailed'))
  } finally {
    if (session.revision() === revision) accepting.value = ''
  }
}

watch(() => session.user?.id, userId => {
  invitations.value = []
  accepted.value = ''
  accepting.value = ''
  if (userId) void load()
}, { immediate: true })
</script>

<template>
  <section class="panel inbox" :aria-label="t('sharing.receivedInvitations')">
    <p v-if="accepted" class="success" role="status">{{ t('sharing.receivedAccepted', { wallet: accepted }) }}</p>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
    <p v-if="loading" class="muted" role="status">{{ t('sharing.loadingReceived') }}</p>
    <ul v-else-if="invitations.length" class="invitations">
      <li v-for="invitation in invitations" :key="invitation.id">
        <div>
          <strong>{{ invitation.budgetSpaceName }}</strong>
          <small>{{ t(`sharing.${invitation.role}`) }} · {{ t('sharing.expiry', { date: formatDate(invitation.expiresAtUtc) }) }}</small>
        </div>
        <el-button type="primary" :disabled="Boolean(accepting)" :loading="accepting === invitation.id" @click="accept(invitation)">
          {{ t('sharing.accept') }}
        </el-button>
      </li>
    </ul>
    <p v-else-if="!error" class="muted">{{ t('sharing.noReceived') }}</p>
    <el-button v-if="error && !invitations.length" :disabled="loading" @click="load">{{ t('operations.retry') }}</el-button>
    <RouterLink v-if="!session.user?.onboardingCompleted" class="button" to="/onboarding">{{ t('sharing.backToSetup') }}</RouterLink>
  </section>
</template>

<style scoped>
.inbox { max-width: 720px; }
.invitations { display: grid; gap: 12px; margin: 0; padding: 0; list-style: none; }
.invitations li { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; padding: 12px 0; }
.invitations li + li { border-top: 1px solid var(--el-border-color-light); }
.invitations small { display: block; color: var(--color-muted); }
.inbox > .button { margin-top: 12px; }
</style>
