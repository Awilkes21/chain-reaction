// Start LabDesk first, or use --online with port 4972 free and a Release build.
// Reuse the portfolio demo's existing browser dependency.
import { createRequire } from 'node:module'
import { readFile, mkdir } from 'node:fs/promises'
import assert from 'node:assert/strict'

const { chromium } = createRequire(new URL('../Web/package.json', import.meta.url))('playwright-core')
const url = 'http://localhost:4972/'
const online = process.argv.includes('--online') ? await (await import('./online.fixture.mjs')).collectorFixture() : null
let browser
try {
  browser = await chromium.launch({ channel: process.env.CHANNEL || 'chrome', headless: true, args: ['--mute-audio'] })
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

  // Round-trip actual bench snapshots as synthetic recordings. No tester data needed.
  await view('playtests')
  const { playtests } = await (await page.request.get(url+'api/catalog')).json()
  const post = (route,data) => page.request.post(url+'api/'+route,{headers:{'X-Lab':'1'},data})
  async function recording(seed,mode,bot) {
    const stream = await post('watch',{seed,mode,bot})
    const frames = (await stream.text()).trim().split('\n').map(JSON.parse)
    const shots = frames.map(f=>{
      const activations=Array(12).fill(0)
      for(const e of f.result.events) if (e.kind==='Hit') activations[e.slot]++
      return {round:f.round,shot:f.shot,quota:f.quota,load:f.load,seconds:6,lead:f.hand[f.lead],
        partner:f.partner==null?null:f.hand[f.partner],rack:f.rack,energy:f.energyBefore,spent:f.result.spent,
        remaining:f.result.energy,dry:f.result.bypasses,hits:f.result.hits,activations,score:f.result.score,
        points:f.points,cleared:['Shopping','Won'].includes(f.phase),deckSize:f.deckSize,cash:f.cash}
    })
    return {version:playtests.version,seed,mode,outcome:frames.at(-1).phase,partial:false,retry:false,shots,
      decisions:[{round:1,action:'Reroll',seconds:3,cashDelta:-1,part:null,plan:null,mod:null,core:null,lane:null,added:[],removed:[]}]}
  }
  const inputs = get('#playtests [type=file]')
  const sample = (name,...runs) => ({name,mimeType:'application/json',buffer:Buffer.from(JSON.stringify({schema:playtests.schema,runs}))})
  const demo = await recording(32,'Standard','planner')
  const close = {...demo,shots:demo.shots.slice(0,1),outcome:'Abandoned'}
  const rival = await recording(31,'Redline','rookie')
  const status = get('#playtests .progress')
  const imported = () => page.waitForFunction(()=>document.querySelector('#playtests .progress').textContent==='Complete')
  await capture('playtests-empty')
  await inputs.setInputFiles([sample('alpha.json',demo,close,{...demo,retry:true}),sample('beta.json',rival)])
  await imported()
  assert.match(await get('#playtests .totals').textContent(),/2 files .*4 of 4 runs .*3 paired/)
  assert.equal(await get('#playtests .paired-bars>div').count(),9)
  await capture('playtests')
  for (const width of [390,720,1280]) {
    await page.setViewportSize({width,height:850})
    assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'Playtest overflow at '+width)
  }
  await page.setViewportSize({width:1440,height:980})
  await get('.first-only input').check()
  assert.match(await get('#playtests .totals').textContent(),/3 of 4 runs .*2 paired/)
  await get('#playtests [name=mode]').selectOption('Standard')
  assert.match(await get('#playtests .totals').textContent(),/2 of 4 runs .*1 paired/)
  await get('.shot-nav .back').click()
  assert.equal(await get('.shot-nav select').inputValue(),String(demo.shots.length-2))
  await get('.attempt .strip select').selectOption('1')
  assert.match(await get('.playtest-title').innerText(),/Abandoned/)
  assert.equal(await get('.bot-trial').count(),0)
  await get('#playtests [name=bot]').selectOption('expert')
  await imported()
  assert.match(await get('.duel').innerText(),/Expert/)
  await get('.bot-trial').click()
  await page.waitForFunction(()=>document.querySelector('#match-id').textContent.includes('Seed 32'))
  assert.equal(await get('#bench select[name=a]').inputValue(),'expert')
  await view('playtests')
  await inputs.setInputFiles(sample('broken.json',{...demo, version:'<script>'}))
  await get('#playtests .problem').waitFor()
  assert.match(await status.innerText(),/Previous batch kept/)
  assert.equal(await get('.paired-bars>div').count(),9)
  await inputs.setInputFiles(sample('incomplete.json',close))
  await imported()
  assert.equal(await get('#playtests .duel').count(),0)
  assert.equal(await get('#playtests .no-match').count(),1)
  await get('#playtests .clear').click()
  assert.ok(await get('.start-test').isVisible())
  assert.equal((await page.request.post(url+'api/playtests?bot=expert',{data:{}})).status(),403)
  assert.equal((await post('playtests?bot=expert',{})).status(),400)
  console.log('Playtest import, matched outcomes, filters, exclusions, corrupt files and clear passed')

  assert.equal((await page.request.post(url+'api/online?bot=standard',{headers:{'Origin':'https://other.example','X-Lab':'1'},data:{}})).status(),403)
  if(online) {
    assert.ok(playtests.online)
    assert.deepEqual(online.requests,[])
    const pull = get('#playtests .online'), older=get('#playtests .older')
    const totals = get('#playtests .totals')
    const item = (id,player,run)=>({
      id:'7c36c96a-e0de-46d8-b12e-'+String(id).padStart(12,'0'),participant:player.repeat(32),
      received:'2026-05-01T02:30:00Z',run
    })
    const latest = item(4,'a',demo), earlier = item(3,'a',close)
    online.reply = {items:[latest,earlier],next:6}
    await pull.click()
    await imported()
    assert.deepEqual(online.requests,['/v1/runs?limit=20'])
    assert.match(await totals.innerText(),/Online .*2 of 2 runs .*1 paired/i)
    assert.match(await get('#playtests .behavior').innerText(),/Participants\s*1\s*2\+ attempts\s*1/i)
    online.reply = {items:[earlier,item(2,'b',rival),item(1,'c',{...demo,version:'0.0.1'})],next:null}
    await older.click()
    await imported()
    assert.equal(online.requests[1],'/v1/runs?limit=20&before=6')
    assert.ok(await older.isHidden())
    assert.match(await totals.innerText(),/4 of 4 runs .*2 paired/i)
    assert.match(await get('#playtests .behavior').innerText(),/Participants\s*3\s*2\+ attempts\s*1/i)
    await capture('playtests-online')
    for(const width of [390,720,1024,1280]) {
      await page.setViewportSize({width,height:850})
      assert.ok(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'Online overflow at '+width)
      if(width===390) await capture('playtests-online-mobile')
    }
    await page.setViewportSize({width:1440,height:980})
    await get('#playtests [name=build]').selectOption(playtests.version)
    assert.match(await totals.innerText(),/3 of 4 runs .*2 paired/i)
    await get('#playtests [name=bot]').selectOption('standard')
    await imported()
    assert.match(await get('.duel').innerText(),/Standard/)
    assert.equal(online.requests.length,2)
    online.reply=null
    await pull.click()
    await get('#playtests .problem').waitFor()
    assert.match(await status.innerText(),/denied.*Previous batch kept/)
    assert.ok(!(await page.content()).includes(online.token))
    online.reply={items:[latest],next:null}
    await pull.click()
    await imported()
    assert.match(await totals.innerText(),/1 of 1 runs .*1 paired/i)
    online.reply={items:[],next:null}
    await pull.click()
    await wait('playtests','No online runs yet')
    assert.equal(await get('#playtests .duel').count(),0)
    await get('#playtests .clear').click()
    console.log('Authenticated online retrieval, filters, grouping, refresh, deduplication and failure recovery passed')
  }

  await view('balance')
  await get('#balance input[name=count]').fill('500')
  const run = get('#balance .primary')
  await run.click()
  await run.click()
  await wait('balance','Stopped')
  for(const width of [390,1280]) {
    await page.setViewportSize({width,height:850})
    for(const name of ['bench','balance','evolution','playtests']) {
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
  online?.close()
  await browser?.close()
}
