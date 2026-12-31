<script setup>
import { nextTick, ref, watch } from 'vue'
import DocumentUpload from './DocumentUpload.vue'

const props = defineProps({
  messages: { type: Array, required: true },
  busy: { type: Boolean, required: true },
})
const emit = defineEmits(['ask'])

const examples = [
  'När betalas lönen ut?',
  'Hur många semesterdagar har jag?',
  'Hur anmäler jag sjukfrånvaro?',
]
const draft = ref('')
const list = ref(null)

function ask(question) {
  if (props.busy || !question.trim()) return
  emit('ask', question.trim())
  draft.value = ''
}

// Keeps the newest message in view.
watch(
  () => [props.messages.length, props.busy],
  async () => {
    await nextTick()
    list.value.scrollTop = list.value.scrollHeight
  },
)
</script>

<template>
  <section class="panel" aria-labelledby="chat-title">
    <div class="panel__header">
      <h2 id="chat-title" class="panel__title">Fråga dokumenten</h2>
      <DocumentUpload />
    </div>

    <div class="panel__body">
      <div class="prompt-suggestions">
        <button
          v-for="example in examples"
          :key="example"
          type="button"
          class="chip-btn"
          :disabled="busy"
          @click="ask(example)"
        >
          {{ example }}
        </button>
      </div>

      <div ref="list" class="message-list" aria-live="polite">
        <p v-if="!messages.length" class="empty-state">
          Ladda upp ett dokument och ställ en fråga om det.
        </p>
        <div
          v-for="(message, index) in messages"
          :key="index"
          class="message"
          :class="`message--${message.role}`"
        >
          {{ message.text }}
        </div>
        <div v-if="busy" class="message message--assistant">Söker i dokumenten…</div>
      </div>

      <form class="chat-form" @submit.prevent="ask(draft)">
        <input
          v-model="draft"
          class="chat-input"
          type="text"
          aria-label="Din fråga"
          placeholder="Ställ en fråga…"
        />
        <button type="submit" class="btn-primary" :disabled="busy || !draft.trim()">Skicka</button>
      </form>
    </div>
  </section>
</template>
