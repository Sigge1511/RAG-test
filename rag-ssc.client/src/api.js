/**
 * @typedef {import('./types/api').ChatRequest} ChatRequest
 * @typedef {import('./types/api').ChatAnswer} ChatAnswer
 * @typedef {import('./types/api').UploadResult} UploadResult
 */

async function send(url, options, errors = {}) {
  let response
  try {
    response = await fetch(url, options)
  } catch {
    throw new Error('Det gick inte att nå servern.')
  }

  if (!response.ok) {
    throw new Error(
      errors[response.status] ??
        `Något gick fel på servern (${response.status}). Kontrollera att appen och databasen körs.`,
    )
  }

  return response.json()
}

/**
 * @param {string} question
 * @param {import('./types/api').ChatTurn[]} history
 * @returns {Promise<ChatAnswer>}
 */
export function askQuestion(question, history) {
  /** @type {ChatRequest} */
  const request = { question, history }

  return send(
    '/api/chat',
    {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(request),
    },
    { 503: 'AI-tjänsten svarar inte just nu, gratiskvoten kan vara slut. Försök igen om en minut.' },
  )
}

/**
 * @param {File} file
 * @returns {Promise<UploadResult>}
 */
export function uploadDocument(file) {
  const form = new FormData()
  form.append('file', file)

  return send(
    '/api/documents',
    { method: 'POST', body: form },
    {
      400: 'Filen kunde inte läsas. Välj en PDF-, .md- eller .txt-fil med text.',
      503: 'Dokumentet är sparat men inte helt sökbart än. Ladda upp det igen om en stund.',
    },
  )
}
