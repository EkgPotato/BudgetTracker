<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { Users } from '@lucide/vue'
import { ApiError, api, apiErrorMessage } from '@/shared/api/client'
import { useSessionStore } from '@/shared/stores/session'
import { useBudgetSpace } from '../stores/budgetSpace'
import { formatDate, t } from '@/shared/i18n/index'
import type { BudgetSpace, BudgetSpaceInvitation, BudgetSpaceMember, BudgetSpaceRole, BudgetSpaceSharing } from '@/shared/api/types'
import AppDialog from '@/shared/ui/AppDialog.vue'

const session = useSessionStore()
const props = defineProps<{ wallet: BudgetSpace }>()
const open = defineModel<boolean>({ required: true })
const { forget, refresh } = useBudgetSpace()
const sharing = ref<BudgetSpaceSharing>()
const loading = ref(false)
const busy = ref(false)
const error = ref('')
const notice = ref('')
const email = ref('')
const inviteRole = ref<BudgetSpaceRole>('editor')
const ownerCount = computed(() => sharing.value?.members.filter(member => member.role === 'owner').length ?? 0)
const roles: BudgetSpaceRole[] = ['owner', 'editor']
const roleAvailable = computed(() => roles.includes(props.wallet.role))
const confirmation = ref<{ label: string; description: string; subject: string; run: () => Promise<void> }>()
let loadVersion = 0

function roleLabel(role: BudgetSpaceRole): string { return t(`sharing.${role}`) }
function isSelf(member: BudgetSpaceMember): boolean { return member.userId === session.user?.id }
function isLastOwner(member: BudgetSpaceMember): boolean { return member.role === 'owner' && ownerCount.value === 1 }

async function load(): Promise<void> {
  if (!open.value || props.wallet.role !== 'owner') return
  const version = ++loadVersion
  loading.value = true
  try {
    const data = await api.sharing(props.wallet.id)
    if (version === loadVersion) sharing.value = data
  } catch (caught: unknown) {
    if (version !== loadVersion) return
    sharing.value = undefined
    error.value ||= apiErrorMessage(caught, t('auth.operationFailed'))
    if (caught instanceof ApiError && caught.status === 403) void refresh().catch(() => undefined)
  } finally { if (version === loadVersion) loading.value = false }
}

async function run(action: () => Promise<void>, success?: string): Promise<void> {
  if (busy.value) return
  busy.value = true
  error.value = ''
  notice.value = ''
  try {
    await action()
    if (success) notice.value = t(success)
  } catch (caught: unknown) {
    error.value = apiErrorMessage(caught, t('auth.operationFailed'))
  } finally {
    await refresh().catch(() => undefined)
    await load()
    busy.value = false
  }
}

function invite(): void {
  if (!email.value) return
  void run(async () => {
    await api.invite(props.wallet.id, email.value, inviteRole.value)
    email.value = ''
    inviteRole.value = 'editor'
  }, 'sharing.invitationSent')
}

function changeRole(member: BudgetSpaceMember, role: BudgetSpaceRole): void {
  if (member.role !== role) void run(() => api.changeWalletRole(props.wallet.id, member.userId, role))
}

function remove(member: BudgetSpaceMember): void {
  confirmation.value = {
    label: 'sharing.remove', description: 'sharing.removeConfirm',
    subject: member.displayName,
    run: () => api.removeWalletMember(props.wallet.id, member.userId),
  }
}

function leave(): void {
  confirmation.value = {
    label: 'sharing.leave', description: 'sharing.leaveConfirm',
    subject: props.wallet.name,
    async run() {
      const id = props.wallet.id
      await api.leaveWallet(id)
      open.value = false
      forget(id)
    },
  }
}

function confirm(): void {
  const action = confirmation.value
  confirmation.value = undefined
  if (action) void run(action.run)
}

function resend(invitation: BudgetSpaceInvitation): void {
  void run(() => api.resendInvite(props.wallet.id, invitation.id), 'sharing.invitationResent')
}

async function retryRole(): Promise<void> {
  busy.value = true
  error.value = ''
  try { await refresh() }
  catch (caught: unknown) { error.value = apiErrorMessage(caught, t('sharing.walletLoadFailed')) }
  finally { busy.value = false }
}

watch([open, () => props.wallet.role], ([shown, role]) => {
  ++loadVersion
  sharing.value = undefined
  loading.value = false
  if (shown && role === 'owner') void load()
  if (!shown) {
    confirmation.value = undefined
    email.value = ''
    inviteRole.value = 'editor'
    error.value = ''
    notice.value = ''
  }
}, { immediate: true })
</script>

<template>
  <AppDialog v-model="open" :title="t('sharing.title')" :description="t('sharing.subtitle', { wallet: wallet.name })" :icon="Users" :busy="busy">
    <p v-if="roleAvailable">{{ t('sharing.currentRole', { role: roleLabel(wallet.role) }) }}</p>
    <p v-else class="notice" role="status">{{ t('sharing.roleUnavailable') }}</p>
    <p v-if="error" class="notice" role="alert">{{ error }}</p>
    <p v-if="notice" class="success" role="status">{{ notice }}</p>
    <template v-if="wallet.role === 'owner'">
      <p v-if="loading && !sharing" class="muted" role="status">{{ t('sharing.loadingMembers') }}</p>
      <section v-if="sharing" class="sharing-section">
        <h3>{{ t('sharing.members') }}</h3>
        <ul class="sharing-list">
          <li v-for="member in sharing.members" :key="member.userId">
            <span>{{ member.displayName }} <small v-if="isSelf(member)">({{ t('sharing.you') }})</small></span>
            <el-select class="sharing-role" :model-value="member.role" :aria-label="t('sharing.memberRole', { name: member.displayName })" :disabled="busy || isLastOwner(member)" @update:model-value="changeRole(member, $event)">
              <el-option v-for="role in roles" :key="role" :value="role" :label="roleLabel(role)" />
            </el-select>
            <el-button v-if="!isSelf(member)" type="danger" plain :disabled="busy || isLastOwner(member)" @click="remove(member)">{{ t('sharing.remove') }}</el-button>
          </li>
        </ul>
      </section>
      <section class="sharing-section">
        <h3>{{ t('sharing.invite') }}</h3>
        <form class="app-dialog-form sharing-invite" @submit.prevent="invite">
          <label>{{ t('sharing.email') }}<el-input v-model.trim="email" type="email" autocomplete="email" required :disabled="busy" /></label>
          <label>{{ t('sharing.role') }}<el-select v-model="inviteRole" :disabled="busy"><el-option v-for="role in roles" :key="role" :value="role" :label="roleLabel(role)" /></el-select></label>
          <el-button class="sharing-send" type="primary" native-type="submit" :loading="busy">{{ t('sharing.invite') }}</el-button>
        </form>
      </section>
      <section v-if="sharing" class="sharing-section">
        <h3>{{ t('sharing.pending') }}</h3>
        <p v-if="!sharing.invitations.length" class="muted">{{ t('sharing.noPending') }}</p>
        <ul v-else class="sharing-list">
          <li v-for="invitation in sharing.invitations" :key="invitation.id">
            <span>{{ invitation.email }} <small>{{ roleLabel(invitation.role) }} · {{ t('sharing.expiry', { date: formatDate(invitation.expiresAtUtc) }) }}</small></span>
            <el-button :disabled="busy" @click="resend(invitation)">{{ t('sharing.resend') }}</el-button>
            <el-button type="danger" plain :disabled="busy" @click="run(() => api.cancelInvite(wallet.id, invitation.id))">{{ t('sharing.cancelInvite') }}</el-button>
          </li>
        </ul>
      </section>
    </template>
    <dl class="sharing-roles">
      <div v-for="role in roles" :key="role">
        <dt>{{ roleLabel(role) }}</dt>
        <dd>{{ t(`sharing.${role}Help`) }}</dd>
      </div>
    </dl>
    <section v-if="confirmation" class="sharing-section" aria-live="polite">
      <strong>{{ confirmation.subject }}</strong>
      <p>{{ t(confirmation.description) }}</p>
      <div class="app-dialog-actions">
        <el-button @click="confirmation = undefined">{{ t('finance.transactions.cancel') }}</el-button>
        <el-button type="danger" @click="confirm">{{ t(confirmation.label) }}</el-button>
      </div>
    </section>
    <template #footer>
      <div v-if="!confirmation" class="app-dialog-actions">
        <el-button v-if="!roleAvailable" :loading="busy" @click="retryRole">{{ t('sharing.retryRole') }}</el-button>
        <el-button v-if="wallet.role === 'editor' || ownerCount > 1" type="danger" plain :disabled="busy" @click="leave">{{ t('sharing.leave') }}</el-button>
        <el-button :disabled="busy" @click="open = false">{{ t('finance.transactions.cancel') }}</el-button>
      </div>
    </template>
  </AppDialog>
</template>

<style scoped>
.notice[role="status"] { background: var(--color-warning-soft); color: var(--color-warning); }
.sharing-section { margin-top: 20px; }
.sharing-section h3 { margin: 0 0 8px; font-size: 14px; }
.sharing-invite { display: grid; grid-template-columns: minmax(0, 1fr) minmax(145px, 1fr); align-items: end; gap: 10px; }
.sharing-invite .el-select { width: 100%; }
.sharing-send { grid-column: 1 / -1; justify-self: start; }
.sharing-roles { display: grid; gap: 10px; margin: 20px 0 0; font-size: 13px; }
.sharing-roles dt { font-weight: 700; }
.sharing-roles dd { margin: 2px 0 0; color: var(--el-text-color-secondary); }
.sharing-list { display: grid; gap: 8px; padding: 0; margin: 0; list-style: none; }
.sharing-list li { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 8px 0; border-bottom: 1px solid var(--el-border-color-light); }
.sharing-list span { flex: 1 1 155px; min-width: 0; overflow-wrap: anywhere; }
.sharing-list small { display: block; color: var(--el-text-color-secondary); }
.sharing-role { width: 130px; }
.sharing-list .el-button + .el-button { margin-left: 0; }
@media (max-width: 480px) {
  .sharing-invite { grid-template-columns: minmax(0, 1fr); }
}
</style>
