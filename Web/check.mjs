import { chromium } from 'playwright-core'
import { readFileSync, mkdirSync } from 'node:fs'
import assert from 'node:assert/strict'
import { once } from 'node:events'

process.env.PORT='0'
const {server}=await import('./serve.mjs')
if (!server.listening) await once(server,'listening')
const base='http://127.0.0.1:'+server.address().port+'/'
const errors=[]
const report={}
const dir='artifacts'
mkdirSync(dir,{recursive:true})
const browser=await chromium.launch({channel:process.env.CHANNEL||'chrome',headless:true})
async function open(width,height,touch=false,reduced=false) {
  const p=await browser.newPage({viewport:{width,height},hasTouch:touch,isMobile:touch,reducedMotion:reduced?'reduce':'no-preference'})
  p.on('pageerror',err=>errors.push(err.message))
  p.on('response',res=>{if(res.status()>=400) errors.push(res.url()+' '+res.status())})
  p.setDefaultTimeout(7000)
  await p.goto(base)
  await ready(p)
  return p
}
async function ready(p) {
  await p.waitForFunction(()=>performance.getEntriesByName('circuit-ready').length)
}
async function metrics(p) {
  return p.evaluate(()=>{
    const resources=[...performance.getEntriesByType('navigation'),...performance.getEntriesByType('resource')]
    const wasm=resources.filter(r=>r.name.endsWith('.wasm'))
    const sum=(set,prop)=>set.reduce((v,r)=>v+r[prop],0)
    return {readyMs:Math.round(performance.getEntriesByName('circuit-ready')[0].startTime),
      requests:resources.length,bytes:sum(resources,'transferSize'),encoded:sum(resources,'encodedBodySize'),
      decoded:sum(resources,'decodedBodySize'), wasmRequests:wasm.length,
      wasmTransfer:sum(wasm,'transferSize'),wasmEncoded:sum(wasm,'encodedBodySize'),wasmDecoded:sum(wasm,'decodedBodySize')}
  })
}
async function snap(p,name) {
  await p.mouse.move(1,1)
  await p.waitForTimeout(80)
  await p.screenshot({path:dir+'/'+name+'.png',fullPage:true})
  const overflow=await p.evaluate(()=>document.documentElement.scrollWidth-innerWidth)
  assert.equal(overflow,0,'horizontal overflow '+name)
}

async function parity() {
  // A separate page talks directly to the published WebAssembly exports, leaving the UI untouched.
  const p=await browser.newPage()
  await p.route(base,route=>route.fulfill({contentType:'text/html',body:'<!doctype html><title>Parity</title>'}))
  await p.goto(base)
  const cases=JSON.parse(readFileSync(dir+'/parity.json','utf8'))
  const result=await p.evaluate(async actions=>{
    const {dotnet}=await import('./_framework/dotnet.js')
    const runtime=await dotnet.create()
    const {Bridge}=await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName)
    const frames=actions.map(({action,a,b})=>JSON.parse(Bridge.Act(action,a,b)))
    Bridge.Act('start',0,-1)
    for(let i=0;i<50;i++) Bridge.Act('select',i%5,-1)
    const start=performance.now()
    let total=0
    for(let i=0;i<1000;i++) total+=JSON.parse(Bridge.Act('select',i%5,-1)).preview.score
    return {frames,ms:performance.now()-start,total}
  },cases.map(({action,a,b})=>({action,a,b})))
  result.frames.forEach((f,i)=>assert.deepStrictEqual(f,cases[i].frame,'Native / browser mismatch at '+i+' '+cases[i].action))
  report.nativeFrames=cases.length
  report.thousandPreviewsMs=Math.round(result.ms)
  console.log('Native / Wasm frames matched',cases.length)
  await p.close()
}
const text=(p,id)=>p.locator('#'+id).innerText()
async function preview(p,n) {assert.equal(await text(p,'preview'),'+'+n)}
async function finishShot(p) {
  await p.waitForFunction(()=>document.querySelector('#fire span').textContent!=='Skip')
}
async function desktop() {
  const p=await open(1440,900)
  report.cold=await metrics(p)
  await snap(p,'desktop')
  await p.reload()
  await ready(p)
  report.warm=await metrics(p)
  await preview(p,36)
  await p.click('#hint')
  assert.match(await text(p,'prompt'),/Hint 1/)
  await p.click('#help')
  await p.keyboard.press('Escape')
  await p.click('#audio')
  assert.equal(await p.getAttribute('#audio','aria-pressed'),'true')
  await p.click('#audio')
  await p.keyboard.press('2')
  await p.keyboard.press('Shift+5')
  await preview(p,32)
  await p.dragAndDrop('[data-slot="0"]','[data-slot="2"]')
  assert.equal(await p.getAttribute('[data-slot="2"]','data-part'),'Bias')
  await p.click('[data-slot="13"]')
  await p.click('[data-slot="1"]')
  await p.click('[data-cross="1"]')
  await preview(p,44)
  await p.keyboard.press('z')
  assert.equal(await p.getAttribute('[data-cross="1"]','aria-pressed'),'false')
  await p.click('[data-cross="1"]')
  await p.click('[data-slot="12"]')
  await p.hover('[data-slot="6"]')
  assert.match(await text(p,'tip'),/44 → 66/)
  await p.keyboard.press('Escape')
  await p.dragAndDrop('[data-slot="12"]','[data-slot="6"]')
  await preview(p,66)
  assert.match(await text(p,'left'),/0/)
  assert.match(await p.locator('[data-node="12"]').innerText(),/44/)
  assert.match(await p.locator('[data-node="13"]').innerText(),/22/)
  await snap(p,'linked')
  await p.click('#trace')
  assert.equal(await p.locator('tr[data-kind="Output"]').count(),4)
  await snap(p,'inspector')
  await p.click('#travel')
  assert.ok(await p.locator('tr[data-kind="Travel"]').count()>10)
  await p.keyboard.press('End')
  await p.waitForFunction(()=>{const c=document.getElementById('content');return c.scrollTop+c.clientHeight>=c.scrollHeight-2})
  await p.keyboard.press('Escape')
  await p.evaluate(()=>{
    window.framesMs=[]
    let last=performance.now()
    function frame(now) {window.framesMs.push(now-last);last=now;window.frameId=requestAnimationFrame(frame)}
    window.frameId=requestAnimationFrame(frame)
  })
  await p.keyboard.press('Space')
  await finishShot(p)
  const durations=await p.evaluate(()=>{cancelAnimationFrame(window.frameId);return window.framesMs.slice(2).sort((a,b)=>a-b)})
  report.animation={frames:durations.length,medianMs:+durations[Math.floor(durations.length*.5)].toFixed(1),
    p95Ms:+durations[Math.floor(durations.length*.95)].toFixed(1),over33ms:durations.filter(t=>t>33.4).length}
  assert.match(await text(p,'prompt'),/66/)
  await snap(p,'clear')
  await p.click('[data-shot="0"]')
  assert.match(await text(p,'content'),/24 \+ 20 \+ 12 \+ 10/)
  await p.keyboard.press('Escape')
  await p.click('#fire')
  assert.equal(await text(p,'quota'),'144')
  await p.emulateMedia({reducedMotion:'reduce'})
  async function move(from,to) {
    await p.click('[data-slot="'+from+'"]')
    await p.click('[data-slot="'+to+'"]')
  }
  async function shoot(cell,points,pair) {
    await p.click('[data-cell="'+cell+'"]')
    if(pair!==undefined) await p.click('[data-link="'+pair+'"]')
    await preview(p,points)
    await p.click('#fire')
    await finishShot(p)
  }
  await move(12,6)
  await move(14,9)
  await shoot(3,84,1)
  await shoot(2,55)
  await shoot(0,45)
  await p.click('#fire')
  assert.equal(await text(p,'quota'),'165')
  await move(12,10)
  await move(13,8)
  await shoot(4,103)
  await shoot(0,96)
  assert.match(await text(p,'prompt'),/All 3 challenges cleared/)
  await snap(p,'finale')
  await p.click('#reset')
  await p.click('[data-level="0"]')
  await p.emulateMedia({reducedMotion:'no-preference'})
  await preview(p,36)
  await p.keyboard.press('b')
  for(let i=0;i<3;i++) {
    await p.click('#fire')
    await p.keyboard.press('Space')
    await finishShot(p)
  }
  assert.match(await text(p,'prompt'),/Out of shots/)
  await p.click('#fire')
  await preview(p,36)
  await p.keyboard.press('r')
  assert.equal(await p.isDisabled('#redraw'),true)
  await p.click('#reset')
  assert.equal(await p.isDisabled('#redraw'),false)
  await p.setViewportSize({width:1280,height:720})
  await snap(p,'laptop')
  await p.close()
}
async function devices() {
  for(const [width,height] of [[820,1180],[390,844],[320,640]]) {
    const p=await open(width,height,true,true)
    if(width===390) report.phone=await metrics(p)
    await snap(p,'touch'+width)
    const tap=sel=>p.tap(sel)
    await tap('[data-cell="1"]')
    await tap('[data-link="4"]')
    await preview(p,32)
    for(const i of [0,2,13,1,1]) await tap('[data-slot="'+i+'"]')
    await tap('[data-do="cross"]')
    await preview(p,44)
    await tap('[data-slot="12"]')
    await tap('[data-slot="6"]')
    await preview(p,66)
    await snap(p,'wired'+width)
    await tap('#fire')
    await finishShot(p)
    assert.match(await text(p,'prompt'),/66/)
    if(width===390) {
      await tap('#reset')
      const cdp=await p.context().newCDPSession(p)
      const from=await p.locator('[data-slot="13"]').boundingBox()
      const to=await p.locator('[data-slot="6"]').boundingBox()
      const touch=(type,rect)=>cdp.send('Input.dispatchTouchEvent',{type,touchPoints:rect?[{x:rect.x+rect.width/2,y:rect.y+rect.height/2}]:[]})
      await touch('touchStart',from)
      await touch('touchMove',to)
      await touch('touchEnd')
      await preview(p,44)
      await tap('#undo')
      await preview(p,36)
      await tap('#solution')
      await tap('[data-do="watch"]')
      await tap('#solution')
      for(const [i,score] of [[0,66],[1,184],[2,199]]) {
        await tap('[data-level="'+i+'"]')
        await tap('#solution')
        await tap('[data-do="watch"]')
        await p.waitForFunction(()=>document.getElementById('prompt').textContent.startsWith('Solution complete'))
        assert.match(await text(p,'prompt'),new RegExp(String(score)))
      }
    }
    await p.close()
  }
}
async function startupFailure() {
  const p=await browser.newPage()
  await p.route('**/_framework/dotnet.js',route=>route.abort())
  await p.goto(base)
  await p.waitForSelector('#boot a',{timeout:5000})
  await p.unroute('**/_framework/dotnet.js')
  await p.click('#boot a')
  await ready(p)
  await preview(p,36)
  await p.close()
}
async function throttled() {
  const p=await browser.newPage({viewport:{width:390,height:844},isMobile:true,hasTouch:true})
  const cdp=await p.context().newCDPSession(p)
  await cdp.send('Network.enable')
  await cdp.send('Network.emulateNetworkConditions',{offline:false,latency:80,downloadThroughput:1250000,uploadThroughput:250000})
  await cdp.send('Emulation.setCPUThrottlingRate',{rate:4})
  await p.goto(base)
  await ready(p)
  report.throttled=await metrics(p)
  await p.close()
}
try {
  report.browser=browser.version()
  await parity()
  await desktop()
  await devices()
  await startupFailure()
  await throttled()
  assert.deepEqual(errors,[])
  console.log('Browser checks passed',JSON.stringify(report,null,2))
} finally {
  if(errors.length) console.error(errors)
  await browser.close()
  server.close()
}
