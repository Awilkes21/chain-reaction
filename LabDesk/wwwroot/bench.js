import { $, $$, options, settings, action, safe, num, title, pad, stream } from './shared.js'
import { rack, animate, cell, socket, tone, signed } from './rack.js'

const key = f => 3*(f.round-1) + f.shot-1
const terminal = (f, past) => f.phase==='Lost'?'Defeated': f.phase==='Won'?'Victory':past?'Round cleared':'Clear'
const lanes = ['a','b']
const reduce = matchMedia('(prefers-reduced-motion:reduce)')
const speeds = [.5,1,2,4,8]

export function bench(root, catalog) {
  root.innerHTML = `<form class="setup">
    ${settings(catalog,32)}
    <button type="button" class="random" title="Random seed" aria-label="Random seed">
      <svg width="21" height="21" viewBox="0 0 24 24" aria-hidden="true"><rect x="2" y="2" width="20" height="20" rx="3" fill="none" stroke="currentColor" stroke-width="2"/>
      <g fill="currentColor"><circle cx="7" cy="7" r="1.7"/><circle cx="17" cy="7" r="1.7"/><circle cx="12" cy="12" r="1.7"/><circle cx="7" cy="17" r="1.7"/><circle cx="17" cy="17" r="1.7"/></g></svg>
    </button>
    <label class="a">Bot A<select name="a">${options(catalog.bots,'planner')}</select></label>
    <label class="b">Bot B<select name="b">${options(catalog.bots,'reinforced')}</select></label>
    ${action('Run match')}
  </form>
  <div class="fault" role="alert" hidden></div>
  <div class="runhead"><h2>Head to head</h2><div class="label" id="match-id"></div>
    <label class="continuous"><input type="checkbox"> Auto-run next seed</label>
    <span class="run-state" role="status"></span></div>
  <div class="pair"><article class="device a"></article><article class="device b"></article></div>
  <div class="controls panel">
    <div class="switches"><button data-dir="-1" aria-label="Previous shot" title="Previous shot [←]">❮</button>
    <button class="play" type="button">Pause</button><button data-dir="1" aria-label="Next shot" title="Next shot [→]">❯</button>
    <select class="speed" aria-label="Playback speed">${speeds.map(n=>`<option value="${n}" ${n===2?'selected':''}>${n}×</option>`).join('')}</select></div>
    <div class="rounds" aria-label="Jump to round"></div>
    <div class="position"><span>Shot</span><b></b><input type="range" min="0" max="1000" value="0" aria-label="Position in shot"></div>
  </div>
  <div class="analysis panel"><div class="strip">
    <h2>Machine inspector</h2>
    <div class="switches lane-select" aria-label="Inspected bot"></div>
    <div class="switches inspector-tabs"><button data-tab="machine">Components</button><button data-tab="moves">Decisions</button></div>
  </div><div class="analysis-body"><div class="detail"></div><div class="events"></div></div></div>`
  const form=$('form',root), controls=form.elements, devices=$$('.device',root)
  const slider=$('.position input',root), play=$('.play',root), rounds=$('.rounds',root)
  const status=$('.run-state',root), fault=$('.fault',root)
  const id=$('#match-id',root), auto=$('.continuous input',root)
  let sets, frames, index, clock, running, shown, controller, loading, params
  let lane=0, slot, tab='machine', lastCursor=-1, raf=0, previous=0
  let keys=[], duration=1
  let champion, nextTimer
  function register(model) {
    champion=model
    for(const bot of lanes) {
      const select=controls[bot]
      if(!select.querySelector('[value=champion]')) select.add(new Option('Champion','champion'))
    }
  }
  function visible(value) {
    clearTimeout(nextTimer)
    shown=value
    if (value && !sets) start()
    if (value) { controlsState(); resume() }
    else { cancelAnimationFrame(raf); raf=0 }
  }
  async function start(args) {
    clearTimeout(nextTimer)
    if(args){
      if(args.champion) register(args.champion)
      for(const k of ['seed','mode','a','b']) controls[k].value=args[k]
    }
    if(!form.reportValidity()) return
    controller?.abort()
    controller=new AbortController()
    const signal=controller.signal
    const seed=+controls.seed.value, mode=controls.mode.value
    params={seed,mode,bots:lanes.map(k=>controls[k].value),champion}
    id.textContent=`${mode}   /   Seed ${seed}`
    fault.hidden=true
    loading=true
    sets=[[],[]]; frames=null; keys=[]; index=0; clock=0; running=!reduce.matches
    lane=0; slot=null; tab='machine'
    status.textContent='Simulating…'
    for (const d of devices) d.innerHTML='<div class="waiting">Reading bot decisions…</div>'
    $('.analysis',root).hidden=true
    rounds.replaceChildren()
    play.disabled=true
    slider.disabled=true
    $$('[data-dir]',root).forEach(b=>b.disabled=true)
    try {
      await Promise.all(params.bots.map((bot,i)=>stream('watch',{bot,seed,mode,champion:bot==='champion'?champion:undefined},signal,frame=>{
        sets[i].push(frame)
        if (!frames && sets.every(a=>a.length)) {
          keys=[0]
          show(0)
          resume()
        }
      })))
      if(signal.aborted) return
      loading=false
      keys=[...new Set(sets.flat().map(key))].sort((a,b)=>a-b)
      if(args?.peak) {
        const best=sets[0].reduce((a,b)=>a.result.score>=b.result.score?a:b)
        go(keys.indexOf(key(best)))
      }
      controlsState()
      resume()
    } catch(e) {
      if(signal.aborted) return
      controller.abort()
      loading=running=false
      fault.hidden=false
      fault.textContent=e.message
      status.textContent='Interrupted'
      if(frames) {auto.checked=false;controlsState()}
    }
  }
  function show(n) {
    index=n
    const k=keys[n]
    frames=sets.map(list=>list.findLast(f=>key(f)<=k))
    duration=Math.max(...frames.map(f=>key(f)===k?f.duration:0))
    clock=reduce.matches && !running ? duration : 0
    slot=null
    for(const [j,f] of frames.entries()) {
      const past=key(f)<k
      const input=cell(f.hand[f.lead])+(f.partner==null?'':' + '+cell(f.hand[f.partner]))
      devices[j].innerHTML=`<div class="device-head">
        <button class="bot" data-lane="${j}"><strong>${'AB'[j]}</strong>${title(f.bot)}</button>
        <div class="station"><span>R${pad(f.round)}</span> ${safe(f.station)}</div>
        <div class="unit-total"><span>Total</span> <b class="read-total"></b></div>
        </div>
        <div class="grid">${rack(f,catalog.parts)}</div>
        <div class="metrics">
          <div><span>Round quota</span><div class="quota-value"><b class="read-points"></b> / ${num(f.quota)}</div><div class="bar"></div></div>
          <div><span>Shot gain</span><b class="read-score"></b></div>
          <div><span>Hits</span><b class="read-hits"></b></div>
          <div><span>Power</span><b class="read-energy"></b></div>
        </div>
        <div class="feed"><span class="label">Input</span><strong>${input}</strong>
          <strong class="outcome" hidden>${terminal(f,past)}</strong><span class="cash">$${f.cashBefore} → $${f.cash}</span></div>`
    }
    $('.analysis',root).hidden=false
    $('.lane-select',root).innerHTML=params.bots.map((b,i)=>`<button class="${lanes[i]}" data-lane="${i}">${'AB'[i]} · ${title(b)}</button>`).join('')
    inspect()
    controlsState()
  }

  function controlsState() {
    if(!frames) return
    clearTimeout(nextTimer)
    const k=keys[index], round=Math.floor(k/3)+1
    const done=index===keys.length-1 && clock>=duration && !loading
    play.disabled=slider.disabled=false
    play.textContent=done?'Restart':running?'Pause':'Play'
    $('.position b',root).textContent=pad(k%3+1)
    status.textContent=!fault.hidden?'Interrupted':loading?'Simulating…':done?'Match complete':running?'Playing':'Paused'
    status.classList.toggle('active',running&&!done)
    if(done && fault.hidden && auto.checked && shown && params.seed<4294967295) {
      status.textContent='Next seed in 3s'
      nextTimer=setTimeout(()=>start({seed:params.seed+1,mode:params.mode,a:params.bots[0],b:params.bots[1],champion:params.champion}),3000)
    }
    for (const b of $$('[data-dir]',root)) b.disabled=!(index + Number(b.dataset.dir) in keys)
    rounds.innerHTML=Array.from({length:9},(_,i)=>{
      const j=keys.findIndex(v=>Math.floor(v/3)===i)
      return `<button data-step="${j}" aria-label="Round ${i+1}" ${round===i+1?'aria-current="step"':''}
        class="${round>i+1?'passed':''} ${i%3===2?'boss':''}" ${j<0?'disabled':''}>${pad(i+1)}</button>`
    }).join('')
  }
  function inspect() {
    const f=frames[lane], board=f.rack.board
    if(slot==null || !board[slot]) slot=f.result.events.find(e=>e.kind==='Hit')?.slot ?? board.findIndex(Boolean)
    const p=board[slot], spec=p&&catalog.parts[p.kind]
    for(const el of $$('[data-lane]',root)) el.setAttribute('aria-pressed',+el.dataset.lane===lane)
    for(const el of $$('[data-tab]',root)) el.setAttribute('aria-pressed',el.dataset.tab===tab)
    devices.forEach((device,i)=>{
      for(const el of $$('.unit',device)) el.classList.toggle('selected',i===lane && tab==='machine' && +el.dataset.slot===slot)
    })
    const detail=$('.detail',root)
    if(tab==='moves') {
      const cards=f.hand.map((c,i)=>`<span class="${i===f.lead||i===f.partner?'chosen':''}">${cell(c)}</span>`)
      detail.innerHTML=`<div class="label">Hand · ${f.deckSize} in deck</div><div class="cards">${cards.join('')}</div>
        <div class="label">Changes before firing</div><p>${safe(f.decisions.join(' · ')||'No changes')}</p>
        <div class="label">Installed rules</div><p>${safe([...f.cores,...f.mods,...f.plans].join(' · ') || 'None')}</p>
        <div class="label">Order · ${f.orderFilled?'filled':'open'}</div><p>${safe(f.order)}</p>
        ${f.load==='Normal'?'':`<p>${safe(f.status||f.rule)}</p>`}`
    } else if(!p) detail.textContent='Empty rack. Signals pass straight through.'
    else {
      const after=f.result.board[slot]
      const hits=f.result.events.filter(e=>e.slot===slot&&e.kind==='Hit')
      detail.innerHTML=`<div class="part-title ${tone(p.kind)}"><div class="glyph">${safe(spec.mark)}</div>
      <div><h3>${spec.name}</h3><span class="label">${socket(slot)} · ${spec.cost}E base · ${p.tripped?'Offline':p.kind==='Fork'?'Split':p.cross?'Crossed':'Straight'}</span></div></div>
      <p>${safe(spec.detail)}</p>
      <div class="readings"><div>Hits<b>${hits.length}</b></div>
      <div>Last signal<b>${hits.length?num(hits.at(-1).before)+' → '+num(hits.at(-1).after):'—'}</b></div>
      <div>Memory<b>${num(p.memory)} → ${after?num(after.memory):'Burnt'}</b></div></div>
      <p class="hint">Select a module on either machine to inspect its shot.</p>`
    }
    lastCursor=-1
    const log=$('.events',root)
    log.innerHTML=`<div class="event-heading"><b>Event trace · R${f.round}.${f.shot}</b><span>${f.probes==null?'':num(f.probes)+' previews  ·  '}${f.result.events.length} events</span></div>
      <div class="event-scroll" tabindex="0"><table><thead><tr><th>Time</th><th>Port</th><th>Event</th><th>Signal</th><th>Power</th><th>Points</th></tr></thead>
      <tbody>${f.result.events.map((e,i)=>`<tr data-event="${i}" class="${e.slot===slot&&tab==='machine'?'marked':''}">
        <td><button title="Seek to event ${i+1}">${f.timing[i].at.toFixed(2)}s</button></td>
        <td>${socket(e.slot)}</td><td>${e.kind} ${e.part?catalog.parts[e.part].name:e.plan||[e.module,e.mod,e.etch,e.boss].find(x=>x&&x!=='None'&&x!=='Normal')||''}</td>
        <td>${num(e.before)} → ${num(e.after)}</td><td>${e.energy}E</td><td>${e.points?signed(e.points):'·'}</td></tr>`).join('')}</tbody></table></div>`
    paint()
  }

  function localTime(f) {return key(f)===keys[index]?Math.min(f.duration,clock):f.duration}
  function paint() {
    slider.value=Math.round(1000*clock/duration)
    frames.forEach((f,j)=>{
      const time=localTime(f)
      animate(devices[j],f,time)
      $('.outcome',devices[j]).hidden=time<f.duration-.22||f.phase==='Playing'
    })
    const f=frames[lane]
    const row=f.timing.findLastIndex(c=>c.at<=localTime(f))
    if(row===lastCursor)return
    lastCursor=row
    const scroller=$('.event-scroll',root)
    $('.current',scroller)?.classList.remove('current')
    const active=$(`[data-event="${row}"]`,scroller)
    if(!active) {scroller.scrollTop=0;return}
    active.classList.add('current')
    if(!scroller.matches(':hover,:focus-within')) scroller.scrollTop=active.offsetTop-75
  }
  function tick(now) {
    raf=0
    if(!frames||!shown||!running)return
    const dt=Math.min(.1,(now-previous)/1000)
    previous=now
    clock=Math.min(duration,clock+dt*Number($('.speed',root).value))
    paint()
    if(clock>=duration) {
      if(index+1<keys.length) show(index+1)
      else if(!loading){running=false;controlsState();return}
    }
    raf=requestAnimationFrame(tick)
  }
  function resume() {
    if(!raf && shown && running && frames) {previous=performance.now();raf=requestAnimationFrame(tick)}
  }
  function go(n) {
    if(n<0 || n>=keys.length)return
    running=false
    show(n); clock=duration; paint(); controlsState()
  }
  function toggle() {
    if(!frames)return
    running=!running
    if(running && clock===duration) {
      if(index===keys.length-1) show(0)
      clock=0
    }
    controlsState();resume()
  }
  play.onclick=toggle
  auto.onchange=controlsState
  slider.oninput=()=>{running=false;clock=slider.value*duration/1000;paint();controlsState()}
  function selectPart(el) {
    lane=devices.indexOf(el.closest('.device')); slot=+el.dataset.slot; tab='machine'; running=false
    const f=frames[lane]
    if (key(f)!==keys[index]) {
      const selected=slot
      show(keys.indexOf(key(f)))
      slot=selected
    }
    const i=f.result.events.findIndex(e=>e.slot===slot && ['Hit','Bypass'].includes(e.kind))
    if(i>=0)clock=f.timing[i].at
    inspect();controlsState()
  }
  root.addEventListener('click',e=>{
    if(!frames)return
    const target=e.target.closest('button,[data-slot],[data-event]')
    if(!target)return
    const {lane:side,tab:next,step,dir,slot:part}=target.dataset
    const event=target.closest('[data-event]')
    if(side!=null||next){
      running=false
      if(side!=null){lane=+side;slot=null}
      if(next)tab=next
      inspect();controlsState()
    } else if(event) {
      running=false
      const f=frames[lane]
      if(key(f)===keys[index]) clock=f.timing[event.dataset.event].at
      else {const at=f.timing[event.dataset.event].at;show(keys.indexOf(key(f)));clock=at}
      paint();controlsState()
    } else if(step!=null)go(+step)
    else if(dir!=null)go(index+Number(dir))
    else if(part!=null) selectPart(target)
  })
  document.addEventListener('keydown',e=>{
    if(!shown||!frames||e.target.closest('input,select,button,a'))return
    const unit=e.target.closest('.unit')
    if(unit&&[' ','Enter'].includes(e.key)){e.preventDefault();selectPart(unit);return}
    if(e.key===' '){e.preventDefault();toggle()}
    if(['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();go(index+(e.key==='ArrowLeft'?-1:1))}
  })
  form.onsubmit=e=>{e.preventDefault();start()}
  $('.random',root).onclick=()=>{controls.seed.value=Math.floor(Math.random()*100000000)}
  return {visible,start,register}
}
