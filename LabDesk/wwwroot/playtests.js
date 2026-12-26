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
  const repeat = new Set()
  const seen = new Set()
  for (const {participant} of rows) {
    if (seen.has(participant)) repeat.add(participant)
    seen.add(participant)
  }
  const stat = (label,value)=>`<div>${label}<b>${value}</b></div>`
  return `<div class="panel behavior">
    <div class="strip"><h2>Human activity</h2><span class="label">All ${attempts.length} attempts in view</span></div>
    <div class="readings">
    ${rows[0].participant ? stat('Participants',seen.size)+stat('2+ attempts',repeat.size) : ''}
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
    <p class="hint">${rows[0].participant ? 'Participant counts use resettable IDs. Shared computers and resets can change the count. ' : ''}Includes incomplete recordings. Times count active seconds since the previous shot or logged action. Purchases include parts, blueprints and kits.</p>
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
    <div><h3>Seed ${run.seed} · ${run.mode}</h3><p class="hint">${row.received?'Received '+safe(row.received)+' UTC · ':''}Build ${safe(run.version)} · ${run.outcome}${run.retry?' · Retry':''} · ${rival}</p></div>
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
    <button class="primary online" ${limit.online?'':'hidden'}>Load online</button>
    <button class="import ${limit.online?'':'primary'}">Import JSON</button>
    <label>Bot opponent<select name="bot">${options(catalog.bots,'standard')}</select></label>
    <label>Difficulty<select name="mode" disabled>${options(['All',...catalog.modes],'All')}</select></label>
    <label hidden>Build<select name="build"></select></label>
    <label class="first-only"><input type="checkbox" disabled>Hide retries</label>
    <button class="clear" disabled>Clear view</button>
  </div>
  <div class="runhead"><h2>Playtests</h2><span class="label totals"></span>
    <button class="older" hidden>Load older</button>
    <span class="progress" role="status"></span></div>
  <div class="panel start-test">
    <div><h2>Players vs bots</h2>
    <p>${limit.online?'Load the latest 20 online attempts or import':'Import'} up to ${maxFiles} desktop exports. Lab runs the selected bot on each completed attempt’s seed and difficulty.</p>
    <p class="hint">Choose one latest file per tester to avoid overlapping runs. Imported files stay on this machine.</p>
    <p class="hint">${limit.online?'Load older adds the next group. Refresh latest replaces the whole view. Clear view leaves the original data intact.':'For online playtests, set CHAIN_TELEMETRY_URL and CHAIN_LAB_TOKEN before launching Lab.'}</p></div>
    <div>${limit.online?'<h3>Online sharing</h3><p>In the game, choose <b>Playtest data → Online sharing → Share new runs</b> before starting a run. Practice stays private.</p>':''}
    <h3>Local recording</h3>
    <ol><li>Open <b>Playtest data</b> in the game’s main menu.</li>
    <li>Choose <b>Record runs locally</b> before starting a new run.</li>
    <li>After playing, choose <b>Export JSON</b>, then <b>Open folder</b>.</li>
    <li>Choose <b>Import JSON</b> here and select the exported files.</li></ol>
    <p class="hint">Lab ${safe(limit.version)} · format ${limit.schema} · ${limit.maxBytes/1048576} MiB per file</p></div>
  </div>
  <div class="human-results"></div>`
  const files=$('[type=file]',root), pick=$('.import',root), clear=$('.clear',root)
  const mode=$('[name=mode]',root), profile=$('[name=bot]',root), first=$('[type=checkbox]',root)
  const online=$('.online',root), older=$('.older',root), build=$('[name=build]',root)
  const note=$('.progress',root), results=$('.human-results',root), intro=$('.start-test',root)
  let source='', records=[], bot=profile.value, controller, before=null

  function draw() {
    const rows=records.filter(({recording:r})=>(mode.value==='All' || r.mode===mode.value)
      && (!build.value || r.version===build.value) && (!first.checked || !r.retry))
    const name=title(bot)
    const matched=count(rows,r=>r.bot)
    intro.hidden=!!records.length
    online.textContent=source==='Online'?'Refresh latest':'Load online'
    older.hidden=!before
    $('.totals',root).textContent=records.length ? `${source} · ${rows.length} of ${records.length} runs · ${matched} paired` :
      source || (limit.online?'Online or local':'Local imports')
    mode.disabled=first.disabled=!records.length
    clear.disabled=!source
    results.replaceChildren()
    if (!records.length) return
    if (!rows.length) {
      results.innerHTML='<p class="hint">No attempts match these filters. Choose All or include retries.</p>'
      return
    }
    results.innerHTML=comparison(rows,name,catalog.parts)+behavior(rows)+`
      <div class="panel attempt">
        <div class="strip"><h2>Inspect attempt</h2>
        <select aria-label="Inspect recording">${rows.map(({recording:r,label},i)=>
          `<option value="${i}">${label} · ${r.mode} #${r.seed} · ${r.outcome}${r.retry?' · Retry':''}${r.partial?' · Partial':''}</option>`).join('')}</select>
        </div><div class="attempt-detail"></div>
      </div>
      <p class="hint">Only complete wins and losses under the current build and rules enter pairs. Each retry counts separately unless hidden. Results describe recorded attempts. They cannot establish a population win rate.</p>`
    const run=$('.attempt select',root)
    run.onchange=()=>inspect($('.attempt-detail',root),rows[+run.value],name,catalog,replay)
    run.onchange()
  }
  function replace(rows, label, cursor=null, reset=false) {
    records=rows
    source=label
    before=cursor
    if (reset) {mode.value='All'; first.checked=false}
    const selected=build.value
    const versions=[...new Set(rows.map(row=>row.recording.version))]
    build.replaceChildren(new Option('All',''), ...versions.map(v=>new Option(v,v)))
    if (!reset && versions.includes(selected)) build.value=selected
    build.parentElement.hidden=versions.length<2
  }

  async function loadFiles(batch, botQuery, signal) {
    if (batch.length>maxFiles || batch.some(f=>!f.size || f.size>limit.maxBytes))
      throw new Error(`Choose up to ${maxFiles} nonempty files of ${limit.maxBytes/1048576} MiB or less.`)
    const pending=[]
    for(const [idx,file] of batch.entries()) {
      let n=0
      note.textContent=`Reading file ${idx+1} of ${batch.length}…`
      try {
        await stream('playtests'+botQuery,file,signal,row=>{
          pending.push({...row,label:`File ${idx+1} / ${++n}`})
          note.textContent=`File ${idx+1} of ${batch.length} · ${pending.length} runs processed`
        })
        signal.throwIfAborted()
      } catch(e) {throw new Error(`File ${idx+1} · ${e.message}`)}
    }
    replace(pending,`${batch.length} file${batch.length===1?'':'s'}`,null,true)
  }

  async function loadOnline(append, botQuery, signal) {
    const pending=new Map(append ? records.map(row=>[row.attempt,row]) : [])
    let cursor
    note.textContent='Fetching online runs…'
    await stream('online'+botQuery+(append?'&before='+encodeURIComponent(before):''),{},signal,frame=>{
      if (!frame.pair) {cursor=frame.next;return}
      const {attempt,participant,received,pair}=frame
      pending.set(attempt,{attempt,participant,received,...pair})
      note.textContent=`${pending.size} online runs processed`
    })
    signal.throwIfAborted()
    if (cursor===undefined) throw new Error('Online study interrupted. Try again.')
    const people=new Map()
    const rows=[...pending.values()].map(row=>{
      if (!people.has(row.participant)) people.set(row.participant,people.size+1)
      return {...row,label:'Participant '+people.get(row.participant)}
    })
    replace(rows,'Online',cursor,source!=='Online')
  }

  // A bot change must compare the exact same sample, even if new uploads arrived.
  // Only the playtest payload goes back to localhost, in bounded groups.
  async function rematch(botQuery, signal) {
    const pending=[]
    note.textContent='Matching…'
    for (let i=0;i<records.length;i+=10) {
      const runs=records.slice(i,i+10).map(row=>row.recording)
      await stream('playtests'+botQuery,{schema:limit.schema,runs},signal,row=>{
        pending.push({...records[pending.length],...row})
        note.textContent=`Matching ${pending.length} of ${records.length}…`
      })
      signal.throwIfAborted()
    }
    records=pending
  }

  async function load(job) {
    if (controller) return
    if (!job) {bot=profile.value;return}
    note.classList.remove('problem')
    controller=new AbortController()
    pick.textContent='Stop'
    profile.disabled=clear.disabled=mode.disabled=first.disabled=online.disabled=older.disabled=build.disabled=true
    try {
      await job('?bot='+encodeURIComponent(profile.value),controller.signal)
      bot=profile.value
      note.textContent=records.length?'Complete':'No online runs yet.'
    } catch(e) {
      note.classList.add('problem')
      note.textContent=(controller.signal.aborted?'Stopped':e.message)
        +(records.length?' Previous batch kept.':'')
    } finally {
      controller=null
      profile.disabled=online.disabled=older.disabled=build.disabled=false
      profile.value=bot
      pick.textContent='Import JSON'
      draw()
    }
  }
  pick.onclick=()=>controller?controller.abort():files.click()
  files.onchange=()=>{const batch=[...files.files];files.value='';if(batch.length)load(loadFiles.bind(null,batch))}
  online.onclick=()=>load(loadOnline.bind(null,false))
  older.onclick=()=>load(loadOnline.bind(null,true))
  profile.onchange=()=>load(records.length?rematch:null)
  mode.onchange=build.onchange=first.onchange=draw
  clear.onclick=()=>{
    replace([],'',null,true)
    note.textContent='';draw()
  }
  draw()
}
