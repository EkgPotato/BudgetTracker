import { registerTranslations } from '@/shared/i18n/index'

registerTranslations({
  en: {
    'operations.retry': 'Try again',
    'operations.refreshFailed': 'Saved successfully, but the data could not be refreshed. Try refreshing; do not submit again.',
    'operations.analyticsFailed': 'Unable to load expense categories.',
    'operations.analyticsLoading': 'Loading expense categories…',
    'operations.categorySaved': 'Category saved.',
    'operations.transferDebit': 'Outgoing transfer',
    'operations.transferCredit': 'Incoming transfer',
    'operations.openingBalance': 'Opening balance',
  },
  pl: {
    'operations.retry': 'Spróbuj ponownie',
    'operations.refreshFailed': 'Zapisano pomyślnie, ale nie udało się odświeżyć danych. Spróbuj odświeżyć stronę; nie zapisuj ponownie.',
    'operations.analyticsFailed': 'Nie udało się pobrać kategorii wydatków.',
    'operations.analyticsLoading': 'Ładowanie kategorii wydatków…',
    'operations.categorySaved': 'Zapisano kategorię.',
    'operations.transferDebit': 'Przelew wychodzący',
    'operations.transferCredit': 'Przelew przychodzący',
    'operations.openingBalance': 'Saldo otwarcia',
  },
})
