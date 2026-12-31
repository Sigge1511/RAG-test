<script setup>
import { ref } from 'vue'
import { uploadDocument } from '../api'

const outcomes = {
  Created: 'är uppladdat och går nu att fråga om.',
  Updated: 'är uppdaterat och går nu att fråga om.',
  Unchanged: 'fanns redan och går att fråga om.',
}

const input = ref(null)
/** 'busy', 'ok' or 'error', and null before the first upload. */
const state = ref(null)
const message = ref('')

async function upload(event) {
  const file = event.target.files[0]
  // Cleared, so that choosing the same file again is a new upload.
  event.target.value = ''
  if (!file) return

  state.value = 'busy'
  message.value = `Laddar upp ${file.name} och gör den sökbar. Stora dokument kan ta några minuter.`
  try {
    const result = await uploadDocument(file)
    state.value = 'ok'
    message.value = `${file.name} ${outcomes[result.status]}`
  } catch (error) {
    state.value = 'error'
    message.value = `${file.name}: ${error.message}`
  }
}
</script>

<template>
  <button type="button" class="chip-btn" :disabled="state === 'busy'" @click="input.click()">
    Ladda upp dokument
  </button>
  <input ref="input" type="file" accept=".pdf,.md,.txt" hidden @change="upload" />

  <!-- Always in the page, so that screen readers announce what appears in it. -->
  <div class="upload-area" role="status">
    <p v-if="state" class="upload-status" :class="`upload-status--${state}`">
      <span v-if="state === 'busy'" class="spinner" aria-hidden="true"></span>
      <span v-else class="upload-status__icon" aria-hidden="true">
        {{ state === 'ok' ? '✓' : '✕' }}
      </span>
      {{ message }}
    </p>
  </div>
</template>
