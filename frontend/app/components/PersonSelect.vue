<script setup lang="ts">
const props = defineProps<{
  id: string
  /** Text for choosing nobody. Leave out when a person is required. */
  emptyLabel?: string
  /** Shown when the chosen person can no longer sign in and so is not on the list. */
  currentName?: string | null
}>()
const model = defineModel<string>({ required: true })
const initial = model.value

const api = useApi()
const people = ref<Person[]>([])
const error = ref('')
const missing = computed(() => initial && !people.value.some(person => person.id === initial))

onMounted(async () => {
  try {
    people.value = await api<Person[]>('/api/people')
  }
  catch (cause) {
    error.value = parseApiError(cause).message
  }
})
</script>

<template>
  <div>
    <select :id="props.id" v-model="model" class="field" :required="!emptyLabel">
      <option value="" :disabled="!emptyLabel">{{ $t(emptyLabel ?? 'Select a person') }}</option>
      <option v-if="missing" :value="initial">{{ currentName }}</option>
      <option v-for="person in people" :key="person.id" :value="person.id">{{ person.name }} ({{ person.email }})</option>
    </select>
    <p v-if="error" class="mt-1 text-sm text-red-600">{{ $t(error) }}</p>
  </div>
</template>
