<script setup lang="ts">
import { useThemeStore } from '@/app/stores/theme'
import { brandAssets, productName } from '@/shared/config/product'

const preferences = useThemeStore()
</script>

<template>
  <img
    :src="preferences.theme === 'dark' ? brandAssets.darkLogo : brandAssets.lightLogo"
    :alt="productName"
    width="266"
    height="80"
  />
</template>
