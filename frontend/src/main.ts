import { createApp } from 'vue'
import { createPinia } from 'pinia'
import App from '@/app/App.vue'
import { router } from '@/app/router/index'
import { locale, setLocale } from '@/shared/i18n/index'
import 'element-plus/dist/index.css'
import 'element-plus/theme-chalk/dark/css-vars.css'
import { useThemeStore } from '@/app/stores/theme'
import { installElementPlus } from '@/app/plugins/elementPlus'
import { installValidationMessages } from '@/app/plugins/validation'
import '@/shared/styles/index.css'

setLocale(locale.value)
installValidationMessages()

const app = createApp(App)
const pinia = createPinia()
app.use(pinia)
useThemeStore(pinia).applyTheme()
app.use(installElementPlus).use(router).mount('#app')
