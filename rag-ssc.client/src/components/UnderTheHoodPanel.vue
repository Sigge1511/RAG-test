<script setup>
defineProps({
  /** @type {import('vue').PropType<import('../types/api').ChatAnswer | null>} */
  answer: { type: Object, default: null },
})

/** @type {Record<import('../types/api').GuardrailStatus, { text: string, style: string }>} */
const statuses = {
  answered: { text: 'Besvarad', style: 'ok' },
  abstained: { text: 'Avstod', style: 'warn' },
  no_context: { text: 'Inget underlag', style: 'warn' },
}

const score = new Intl.NumberFormat('sv-SE', {
  minimumFractionDigits: 3,
  maximumFractionDigits: 3,
})
</script>

<template>
  <aside class="panel" aria-labelledby="hood-title">
    <div class="panel__header">
      <h2 id="hood-title" class="panel__title">Under huven</h2>
    </div>

    <div class="panel__body">
      <p v-if="!answer" class="empty-state">
        Källor, likhetspoäng och svarstid visas här när du fått ett svar.
      </p>

      <template v-else>
        <div class="telemetry-grid">
          <div class="metric-card">
            <span class="metric-card__label">Svarstid</span>
            <span class="metric-card__value">{{ answer.latencyMs }} ms</span>
          </div>
          <div class="metric-card">
            <span class="metric-card__label">Status</span>
            <span class="metric-card__value">
              <span class="status-badge" :class="`status-badge--${statuses[answer.guardrailStatus].style}`">
                {{ statuses[answer.guardrailStatus].text }}
              </span>
            </span>
          </div>
          <div class="metric-card metric-card--wide">
            <span class="metric-card__label">Sökte efter</span>
            <span class="metric-card__value">{{ answer.searchQuery }}</span>
          </div>
        </div>

        <h3 class="source-heading">Källor ({{ answer.sources.length }})</h3>
        <ul class="source-list">
          <li v-for="(source, index) in answer.sources" :key="index" class="source-card">
            <div class="source-card__meta">
              <span>{{ source.documentTitle }}</span>
              <span class="source-card__score">likhet {{ score.format(source.similarityScore) }}</span>
            </div>
            <p class="source-card__excerpt">{{ source.excerpt }}</p>
          </li>
        </ul>
      </template>
    </div>
  </aside>
</template>
