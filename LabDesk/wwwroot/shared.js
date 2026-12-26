export const $ = (q, parent = document) => parent.querySelector(q)
export const $$ = (q, parent = document) => [...parent.querySelectorAll(q)]
export const num = value => value.toLocaleString('en-US', {maximumFractionDigits: 1})
export const percent = n => num(n * 100) + '%'
export const pad = n => String(n).padStart(2, '0')
export const title = s => s.charAt(0).toUpperCase() + s.slice(1)
export const safe = text => String(text).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
export const options = (items, active) => items.map(x => `<option value="${x}" ${x === active ? 'selected' : ''}>${title(x)}</option>`).join('')
export const numeric = (field, caption, value, min, max) =>
  `<label>${caption}<input type="number" name="${field}" value="${value}" min="${min}" max="${max}" required></label>`
export const settings = (catalog, seed, mode = 'Standard', max = 4294967295) =>
  `${numeric('seed','Seed',seed,0,max)}<label>Difficulty<select name="mode">${options(catalog.modes, mode)}</select></label>`
export const action = label => `<button class="primary" type="submit"><span aria-hidden="true">▶</span>${label}</button>`
export function download(filename, content, type = 'text/plain') {
  const link = document.createElement('a')
  link.href = URL.createObjectURL(new Blob([content], { type }))
  link.download = filename
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 5000)
}

export async function stream(api, body, signal, receive) {
  const response = await fetch('/api/' + api, {
    method: 'POST', headers: {'Content-Type':'application/json','X-Lab':'1'},
    body: body instanceof Blob ? body : JSON.stringify(body), signal
  })
  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader()
  let pending = '', count = 0
  while (true) {
    const {done, value} = await reader.read()
    if (done) break
    const lines = (pending + value).split('\n')
    pending = lines.pop()
    for (const line of lines) {
      if (!line) continue
      const data = JSON.parse(line)
      if (data.error) throw new Error(data.error)
      if (signal.aborted) return
      count++
      receive(data)
    }
  }
  if (!response.ok || !count || pending) throw new Error('Incomplete response. Check the local Lab console.')
}

// One active experiment per study. Retain all completed frames after a stop.
export function experiment(root, api, request, render) {
  const form = $('form',root), note = $('.progress',root), run = $('.primary',form)
  const startLabel = run.innerHTML
  let controller
  run.addEventListener('click', e => {
    if (!controller) return
    e.preventDefault()
    controller.abort()
  })
  form.addEventListener('submit', async e => {
    e.preventDefault()
    if (controller) return
    controller = new AbortController()
    let frames = 0
    try {
      const params = request(form.elements)
      note.textContent = 'Starting…'
      run.innerHTML = '■ &nbsp; Stop'
      $$('input, select', form).forEach(el => el.disabled = true)
      await stream(api,params,controller.signal, data => {
        frames++
        note.textContent = render(data, params, frames)
      })
      if (controller.signal.aborted) throw controller.signal.reason
      note.textContent += ' · Complete'
    } catch (e) {
      note.textContent = controller.signal.aborted ? (frames ? note.textContent + ' · Stopped' : 'Stopped') : e.message
    } finally {
      controller = null
      run.innerHTML = startLabel
      $$('input, select', form).forEach(el => el.disabled = false)
    }
  })
}
