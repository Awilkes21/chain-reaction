// Start LabDesk first. Reuse the portfolio demo's existing browser dependency.
import { createRequire } from 'node:module'
import { readFile, mkdir } from 'node:fs/promises'
import assert from 'node:assert/strict'

const { chromium } = createRequire(new URL('../Web/package.json', import.meta.url))('playwright-core')
const url = 'http://localhost:4972/'
const browser = await chromium.launch({ channel: process.env.CHANNEL || 'chrome', headless: true, args: ['--mute-audio'] })
try {
  const page = await browser.newPage({ viewport: { width: 1440, height: 980 } })
  const errors = []
  page.on('pageerror', e => errors.push(e.message))
  page.setDefaultTimeout(20000)
  const get = selector => page.locator(selector)
  const view = name => get('[data-view="'+name+'"]').click()
  const wait = (name, text='Complete') => page.waitForFunction(([id,t]) =>
    document.querySelector('#'+id+' .progress').textContent.includes(t), [name,text])
  async function capture(name) {
    if (!process.argv.includes('--capture')) return
    await mkdir('.godot', {recursive:true})
    await page.mouse.move(1,1)
    await page.screenshot({path:'.godot/desk-'+name+'.png', fullPage:true})
  }
  async function download(selector) {
    const [file] = await Promise.all([page.waitForEvent('download'), get(selector).click()])
    return readFile(await file.path(),'utf8')
  }
  await page.goto(url)
  await get('#bench .rounds button').nth(5).click()
  assert.equal(await get('.device .read-score').count(),2)
  await get('.device.b .unit[data-slot="2"]').click()
  assert.ok(await get('.detail').innerText())
  assert.ok(+await get('.position input').inputValue()>0)
  await capture('bench')
  await get('[data-tab="moves"]').click()
  assert.match(await get('.detail').innerText(),/hand/i)
  await get('.position input').fill('0')
  assert.match(await get('.read-score').first().textContent(),/^\+?0$/)
  await get('.speed').selectOption('4')
  await get('.play').click()
  await page.waitForFunction(()=> +document.querySelector('.position input').value>0)
  await get('.play').click()
  await get('#guide').click()
  assert.ok(await get('dialog').isVisible())
  await page.keyboard.press('Escape')
  // Continuous playback should automatically start the next seed.
  await get('.rounds button').last().click()
  while (await get('[data-dir="1"]').isEnabled()) await get('[data-dir="1"]').click()
  await get('.continuous input').check()
  await page.waitForFunction(()=>document.querySelector('#match-id').textContent.includes('Seed 33'))
  await get('.continuous input').uncheck()
  console.log('Bench playback, inspection and decisions passed')

  await view('balance')
  await wait('balance')
  assert.equal(await get('.scores tbody tr').count(),3)
  assert.equal(await get('.heat tbody tr').count(),16)
  await capture('balance')
  await get('.usage select').selectOption({index:1})
  await get('[data-metric="hits"]').click()
  assert.equal(await get('[data-metric="hits"]').getAttribute('aria-pressed'),'true')
  assert.match(await download('.export'),/Matched seeds 31001.*31032/)
  console.log('Heatmap and Markdown export passed')

  await view('evolution')
  await wait('evolution')
  const candidates = get('.tree-wrap [data-node]')
  assert.equal(await candidates.count(),36)
  await capture('evolution')
  await candidates.nth(7).click()
  assert.match(await get('.traits').innerText(), /candidate #/i)
  await get('select[aria-label="Training metric"]').selectOption('speed')
  const checkpoint = JSON.parse(await download('.checkpoint'))
  assert.equal(checkpoint.Generation,6)
  assert.ok(checkpoint.Champion)
  await get('.compare').click()
  await wait('balance')
  assert.match(await get('#balance .info').innerText(),/4000009/)
  assert.match(await get('.scores tbody').innerText(),/champion/i)
  const peak = get('[data-best="1"]')
  const points = (await peak.innerText()).replace(/\D/g,'')
  await peak.click()
  await page.waitForFunction(n => document.querySelector('.device.a .read-score')?.textContent.replace(/\D/g,'')===n,points)
  console.log('Evolution, checkpoint, held-out comparison and peak replay passed')

  await view('balance')
  await get('#balance input[name=count]').fill('500')
  const run = get('#balance .primary')
  await run.click()
  await run.click()
  await wait('balance','Stopped')
  for(const width of [390,1280]) {
    await page.setViewportSize({width,height:850})
    for(const name of ['bench','balance','evolution']) {
      await view(name)
      await get('#'+name).waitFor({state:'visible'})
      assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),name+' overflow at '+width)
    }
  }
  assert.equal((await page.request.post(url+'api/train',{data:{}})).status(),403)
  assert.equal((await page.request.post(url+'api/train',{headers:{'X-Lab':'1'},data:{}})).status(),400)
  assert.deepEqual(errors,[])
  console.log('Cancellation, responsive widths and rejected requests passed')
} finally {
  await browser.close()
}
