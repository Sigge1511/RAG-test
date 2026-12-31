<script setup>
import { ref } from 'vue'
import { askQuestion } from './api'
import ChatPanel from './components/ChatPanel.vue'
import UnderTheHoodPanel from './components/UnderTheHoodPanel.vue'

const messages = ref([])
/** @type {import('vue').Ref<import('./types/api').ChatAnswer | null>} */
const latest = ref(null)
const busy = ref(false)

async function ask(question) {
  messages.value.push({ role: 'user', text: question })
  latest.value = null
  busy.value = true
  try {
    latest.value = await askQuestion(question)
    messages.value.push({ role: 'assistant', text: latest.value.answer })
  } catch (error) {
    messages.value.push({ role: 'assistant', text: error.message })
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <header class="app-header">
    <h1 class="app-header__title">RAG-SSC – dokumentassistent</h1>
    <span class="app-header__badge">Prototyp · arbetsprov</span>
  </header>

  <main class="dashboard-grid">
    <ChatPanel :messages="messages" :busy="busy" @ask="ask" />
    <UnderTheHoodPanel :answer="latest" />
  </main>
</template>
