import { $, num, title, percent, pad, safe, options, stream } from './shared.js'
import { rack, cell, signed } from './rack.js'

const maxFiles = 10
const count = (items, test) => items.filter(test).length
const sum = (items, value) => items.reduce((n, item) => n + value(item), 0)
const ratio = (n, total) => total ? percent(n / total) : '—'
const median = values => {
  if (!values.length) return '—'
  values.sort((a,b)=>a-b)
  const i = Math.floor(values.length / 2)
  return num((values[i] + values[Math.floor((values.length-1)/2)]) / 2) + 's'
}

function metrics(rows) {
  const shots = sum(rows, r=>r.shots)
  return {
    wins: count(rows, r=>r.won),
    links: ratio(sum(rows, r=>r.linked), shots),
    dry: ratio(sum(rows, r=>r.dryShots), shots),
    clears: Array.from({length:9}, (_,i)=>count(rows, r=>r.clears>i)),
    active: part => count(rows, r=>r.active.includes(part))
  }
}

function comparison(rows, name, parts) {
  const pairs = rows.filter(row=>row.bot)
  if (!pairs.length) return `<div class="panel no-match">
    <h2>No comparable results</h2>
    <p>Start recording before a new run and play to victory or defeat on this build. You can still inspect every recorded attempt below.</p></div>`

  const human = metrics(pairs.map(r=>r.player))
  const bot = metrics(pairs.map(r=>r.bot))
  const n = pairs.length
  const unique = new Set(pairs.map(({recording:r})=>r.mode+'/'+r.seed)).size
  const gains = count(pairs, r=>r.player.won && !r.bot.won)
  const losses = count(pairs, r=>!r.player.won && r.bot.won)
  const line = (label, side, m)=>`<tr class="${side}">
    <td>${label}</td><td>${m.wins} / ${n}</td><td>${ratio(m.wins,n)}</td><td>${m.links}</td><td>${m.dry}</td></tr>`
  const activity = Object.entries(parts).map(([part, p])=>({
    name:p.name, human:human.active(part), bot:bot.active(part)
  })).filter(p=>p.human || p.bot)
    .sort((p,q)=>Math.abs(q.human-q.bot)-Math.abs(p.human-p.bot) || q.human-p.human)
  return `<div class="duel">
    <div class="panel">
      <div class="strip"><h2>Matched runs</h2><span class="label">${n} pairs · ${unique} distinct seed / mode pairs</span></div>
      <div class="tablewrap"><table aria-label="Matched run results"><thead>
        <tr><th>Side</th><th>Wins</th><th>Win %</th><th>Linked</th><th>Dry</th></tr></thead>
        <tbody>${line('Human','a',human)}${line(name,'b',bot)}</tbody></table></div>
      <p class="paired">Human alone won <b>${gains}</b> · ${name} alone won <b>${losses}</b> · Same outcome <b>${n-gains-losses}</b></p>
      <p class="hint">Linked and dry show the share of each side’s shots with a partner or at least one bypass. Repeated seeds reuse the same bot result.</p>
    </div>
    <div class="panel">
      <div class="strip"><h2>Round clears</h2><span class="key orange">Human</span><span class="key blue">${name}</span></div>
      <div class="paired-bars">${human.clears.map((v,i)=>`<div title="Round ${i+1} · Human ${v} · ${name} ${bot.clears[i]}">
        <div><span class="a" style="--fraction:${v/n}"><em>${v}</em></span>
        <span class="b" style="--fraction:${bot.clears[i]/n}"><em>${bot.clears[i]}</em></span></div>
        <b>${pad(i+1)}</b></div>`).join('')}</div>
      <p class="hint">Clears out of ${n} matched attempts on the same seeds and difficulties. Routes and later offers can differ.</p>
    </div>
    <div class="panel uptake">
      <div class="strip"><h2>Parts activated</h2><span class="key orange">Human</span><span class="key blue">${name}</span></div>
      <div class="usage-list">${activity.map(p=>`<div><span>${p.name}</span>
        <span class="a">${ratio(p.human,n)}</span>
        <div class="tracks" aria-hidden="true"><i class="a" style="width:${p.human/n*100}%"></i><i class="b" style="width:${p.bot/n*100}%"></i></div>
        <span class="b">${ratio(p.bot,n)}</span></div>`).join('') || 'No components fired.'}</div>
      <p class="hint">Share of matched runs with a hit, sorted by largest gap. Access to parts and time spent alive affect this comparison.</p>
    </div>
  </div>`
}

function behavior(rows) {
  const attempts = rows.map(row=>row.recording)
  const decisions = attempts.flatMap(r=>r.decisions)
  const shots = attempts.flatMap(r=>r.shots)
  const stat = (label,value)=>`<div>${label}<b>${value}</b></div>`
  return `<div class="panel behavior">
    <div class="strip"><h2>Human activity</h2><span class="label">All ${attempts.length} attempts in view</span></div>
    <div class="readings">
    ${stat('Abandoned',count(attempts, r=>r.outcome==='Abandoned'))}
    ${stat('Unfinished',count(attempts, r=>r.outcome==='Active'))}
    ${stat('Retries',count(attempts, r=>r.retry))}
    ${stat('Shots',shots.length)}
    ${stat('Median to fire',median(shots.map(s=>s.seconds)))}
    ${stat('Median action',median(decisions.map(d=>d.seconds)))}
    ${stat('Purchases',count(decisions,d=>['Buy','Blueprint','Install'].includes(d.action)))}
    ${stat('Rerolls',count(decisions,d=>d.action==='Reroll'))}
    ${stat('Deck edits',count(decisions,d=>d.added.length+d.removed.length>0))}
    </div>
    <p class="hint">Includes incomplete recordings. Times count active seconds since the previous shot or logged action. Purchases include parts, blueprints and kits.</p>
  </div>`
}

function actionNote(d) {
  const changes = [...d.added.map(c=>'+'+cell(c)), ...d.removed.map(c=>'−'+cell(c))]
  const fields = [d.action,d.part,d.plan,d.mod,d.core,d.lane==null?'':'lane '+(d.lane+1),
    ...changes,d.cashDelta?'$'+signed(d.cashDelta):''].filter(Boolean)
  return `<li data-fired="${d.fired}"><span>R${pad(d.round)}</span> ${safe(fields.join(' · '))} <span>${d.seconds}s</span></li>`
}

function inspect(panel, row, name, catalog, replay) {
  const run = row.recording
  const shots = run.shots
  const other = name==='Expert' ? 'Planner' : 'Expert'
  const rival = row.bot ? `Player ${row.player.clears} clears in ${row.player.shots} shots · ${name} ${row.bot.won?'won':'lost'} · ${row.bot.clears} clears · ${row.bot.shots} shots`
    : `Excluded from pairing · ${safe(row.excluded)}`
  panel.innerHTML=`<div class="playtest-title">
    <div><h3>Seed ${run.seed} · ${run.mode}</h3><p class="hint">Build ${safe(run.version)} · ${run.outcome}${run.retry?' · Retry':''} · ${rival}</p></div>
    ${row.bot?`<button class="bot-trial">Watch ${name} vs ${other} ↗</button>`:''}
    </div>
    <div class="attempt-body">
      <div class="recorded">
        ${shots.length?`<div class="shot-nav">
        <label class="label">Human shot <select>${shots.map((s,i)=>`<option value="${i}">R${pad(s.round)}.${s.shot} · ${signed(s.score)}${s.cleared?' · Clear':''}</option>`).join('')}</select></label>
        <button class="back" aria-label="Previous recorded shot">❮</button><button class="forward" aria-label="Next recorded shot">❯</button>
        </div><div class="snapshot a"></div>`:'<p class="hint">No shots recorded for this attempt.</p>'}
      </div>
      <div class="decision-list">
        <h3>Actions · ${run.decisions.length}</h3>
        ${run.decisions.length && shots.length?`<p class="hint">Highlighted actions preceded the selected shot.</p>`:''}
        <ol tabindex="0">${run.decisions.map(actionNote).join('') || '<li>No actions recorded.</li>'}</ol>
      </div>
    </div>`
  if (row.bot) $('.bot-trial',panel).onclick=()=>replay({
    seed:run.seed,mode:run.mode,a:name.toLowerCase(),b:other.toLowerCase()
  })
  if (!shots.length) return
  const picker=$('select',panel), prev=$('.back',panel), next=$('.forward',panel)
  function show(i) {
    picker.selectedIndex=i
    prev.disabled=i===0
    next.disabled=i===shots.length-1
    const s=shots[i]
    const actions=$('.decision-list ol',panel)
    for (const item of actions.children) {
      const linked=+item.dataset.fired===run.startedAfter+i
      item.classList.toggle('earlier',linked)
    }
    const first=$('.earlier',actions)
    if(first) actions.scrollTop=first.offsetTop-actions.offsetTop
    $('.snapshot',panel).innerHTML=`<div class="grid">${rack(s,catalog.parts)}</div>
      <div class="feed"><b>${safe(cell(s.lead)+(s.partner?' + '+cell(s.partner):''))}</b>
      <span>${s.load==='Normal'?'':safe(catalog.loads[s.load])+' · '}+${num(s.score)} · ${num(s.points)} / ${num(s.quota)} quota</span>
      <span>${s.seconds}s · ${s.deckSize} cells · $${s.cash}</span></div>
      <p class="hint">Labels show hits per socket. ${s.energy}E at start · ${s.spent}E spent · ${s.remaining}E left · ${s.dry} bypasses</p>`
  }
  prev.onclick=()=>show(picker.selectedIndex-1)
  next.onclick=()=>show(picker.selectedIndex+1)
  picker.onchange=()=>show(picker.selectedIndex)
  show(shots.length-1)
}

export function playtests(root, catalog, replay) {
  const limit=catalog.playtests
  root.innerHTML=`<div class="setup test-tools">
    <input type="file" multiple hidden accept=".json,application/json" aria-label="Playtest files">
    <button class="primary import">Import JSON</button>
    <label>Bot opponent<select name="bot">${options(catalog.bots,'standard')}</select></label>
    <label>Difficulty<select name="mode" disabled>${options(['All',...catalog.modes],'All')}</select></label>
    <label class="first-only"><input type="checkbox" disabled>Hide retries</label>
    <button class="clear" disabled>Clear</button>
  </div>
  <div class="runhead"><h2>Playtests</h2><span class="label totals"></span><span class="progress" role="status"></span></div>
  <div class="panel start-test">
    <div><h2>Players vs bots</h2>
    <p>Import up to ${maxFiles} desktop exports. Lab runs the selected bot on each completed attempt’s seed and difficulty.</p>
    <p class="hint">Choose one latest file per tester to avoid overlapping runs. Each file stays on this machine. Lab keeps results in memory until you clear or refresh.</p></div>
    <div><h3>Collect a recording</h3>
    <ol><li>Open <b>Playtest data</b> in the game’s main menu.</li>
    <li>Turn on <b>Record runs</b> before starting a new run.</li>
    <li>After playing, choose <b>Export JSON</b>, then <b>Open folder</b>.</li>
    <li>Choose <b>Import JSON</b> here and select the exported files.</li></ol>
    <p class="hint">Lab ${safe(limit.version)} · format ${limit.schema} · ${limit.maxBytes/1048576} MiB per file</p></div>
  </div>
  <div class="human-results"></div>`
  const files=$('[type=file]',root), pick=$('.import',root), clear=$('.clear',root)
  const mode=$('[name=mode]',root), profile=$('[name=bot]',root), first=$('[type=checkbox]',root)
  const note=$('.progress',root), results=$('.human-results',root), intro=$('.start-test',root)
  let sources=[], records=[], bot=profile.value, controller

  function draw() {
    const rows=records.filter(({recording:r})=>(mode.value==='All' || r.mode===mode.value) && (!first.checked || !r.retry))
    const name=title(bot)
    const matched=count(rows,r=>r.bot)
    intro.hidden=!!sources.length
    $('.totals',root).textContent=records.length ? `${sources.length} file${sources.length===1?'':'s'} · ${rows.length} of ${records.length} runs · ${matched} paired` : 'Local imports'
    clear.disabled=mode.disabled=first.disabled=!sources.length
    results.replaceChildren()
    if (!records.length) return
    if (!rows.length) {
      results.innerHTML='<p class="hint">No attempts match these filters. Choose All or include retries.</p>'
      return
    }
    results.innerHTML=comparison(rows,name,catalog.parts)+behavior(rows)+`
      <div class="panel attempt">
        <div class="strip"><h2>Inspect attempt</h2>
        <select aria-label="Inspect recording">${rows.map(({recording:r,file,n},i)=>
          `<option value="${i}">File ${file} / ${n} · ${r.mode} #${r.seed} · ${r.outcome}${r.retry?' · Retry':''}${r.partial?' · Partial':''}</option>`).join('')}</select>
        </div><div class="attempt-detail"></div>
      </div>
      <p class="hint">Only complete wins and losses under the current build and rules enter pairs. Each retry counts separately unless hidden. Results describe recorded attempts. They cannot establish a population win rate.</p>`
    const run=$('.attempt select',root)
    run.onchange=()=>inspect($('.attempt-detail',root),rows[+run.value],name,catalog,replay)
    run.onchange()
  }
  async function load(batch) {
    if (!batch.length || controller) return
    note.classList.remove('problem')
    const pending=[]
    let file=0
    const challenger=profile.value
    controller=new AbortController()
    pick.textContent='Stop import'
    profile.disabled=clear.disabled=mode.disabled=first.disabled=true
    try {
      if (batch.length>maxFiles || batch.some(f=>!f.size || f.size>limit.maxBytes))
        throw new Error(`Choose up to ${maxFiles} nonempty files of ${limit.maxBytes/1048576} MiB or less.`)
      for (const source of batch) {
        file++
        let n=0
        note.textContent=`Reading file ${file} of ${batch.length}…`
        await stream('playtests?bot='+encodeURIComponent(challenger),source,controller.signal,row=>{
          pending.push({...row,file,n:++n})
          note.textContent=`File ${file} of ${batch.length} · ${pending.length} runs processed`
        })
        controller.signal.throwIfAborted()
      }
      if (batch!==sources) {mode.value='All'; first.checked=false}
      records=pending
      sources=batch
      bot=challenger
      note.textContent='Complete'
    } catch(e) {
      note.classList.add('problem')
      note.textContent=(controller.signal.aborted?'Stopped':(file?`File ${file} · `:'')+e.message)
        +(records.length?' Previous batch kept.':'')
    } finally {
      controller=null
      profile.disabled=false
      profile.value=bot
      pick.textContent='Import JSON'
      draw()
    }
  }
  pick.onclick=()=>controller?controller.abort():files.click()
  files.onchange=()=>{const batch=[...files.files];files.value='';load(batch)}
  profile.onchange=()=>load(sources)
  mode.onchange=first.onchange=draw
  clear.onclick=()=>{
    sources=[];records=[];first.checked=false;mode.value='All'
    note.textContent='';draw()
  }
  draw()
}
