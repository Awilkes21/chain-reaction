import { $, $$, action, settings, numeric, experiment, num, pad, percent, title, safe, download } from './shared.js'

const roundNames=Array.from({length:9},(_,i)=>'R'+pad(i+1))
function report(data, params) {
  const {mode,seed} = params
  const lines = [`# Chain Reaction Lab · ${mode}`,'',
    `Matched seeds ${seed}–${seed+data.completed-1} (${data.completed} of ${data.count} requested per bot). Baseline is ${title(data.bots[0].bot)}.`,'',
    '| Bot | Wins | Win rate | 95% Wilson interval | Gains | Losses | Mean shots | Mean output | Median peak | Best shot | Seed | Dry passes | Limited shots |',
    '|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
  for(const b of data.bots) lines.push(`| ${title(b.bot)} | ${b.wins} | ${percent(b.wins/data.completed)} | ${percent(b.low95)}–${percent(b.high95)} | ${b.gains} | ${b.losses} | ${num(b.meanShots)} | ${num(b.meanScore)} | ${b.medianPeak} | ${b.peak} | ${b.peakSeed} | ${b.dry} | ${b.limited} |`)
  lines.push('','Gains and losses count opposite results against the baseline. Each interval describes one bot.','','## Observations','',...data.findings.map(f=>'- '+f))
  for(const bot of data.bots){
    lines.push('',`## ${title(bot.bot)}`,'','| Round | Reached | Cleared | One shot |','|---|---:|---:|---:|')
    bot.rounds.forEach((r,i)=>lines.push(`| ${roundNames[i]} | ${r.reached} | ${r.cleared} | ${r.oneShot} |`))
    lines.push('','Each entry gives runs with an activation / total hits, including repeats.','',
      '| Part | '+roundNames.join(' | ')+' |','|---|'+'---:|'.repeat(9))
    for(const p of bot.parts)lines.push('| '+p.name+' | '+p.active.map((n,i)=>n+' / '+p.hits[i]).join(' | ')+' |')
  }
  if(data.examples.length)lines.push('','## First split outcomes','',...data.examples.map(x=>`- Seed ${x.seed} won by ${x.winners.join(', ')}`))
  if(params.champion)lines.push('','## Champion weights','',JSON.stringify(params.champion))
  return lines.join('\n')+'\n'
}

export function balance(root, catalog, replay) {
  const check=(name,on)=>`<label><input type="checkbox" name="profile" value="${name}" ${on?'checked':''}>${title(name)}</label>`
  root.innerHTML=`<form class="setup study-config">
    ${settings(catalog,31001)} ${numeric('count','Seeds per bot',32,1,500)}
    ${action('Run study')}
    <fieldset><legend>Compare bots</legend>
      <div class="profiles">${catalog.bots.map(b=>check(b,['standard','planner','expert'].includes(b))).join('')}</div>
    </fieldset>
  </form>
  <div class="runhead"><h2>Balance study</h2><span class="label info"></span><span role="status" class="progress"></span>
    <button class="export" disabled>↓ Report .md</button></div>
  <div class="results" hidden>
    <div class="panel tablewrap"><table class="scores"><thead><tr><th>Bot</th><th>Win rate</th><th>Wins</th><th>95% interval</th><th>Won only</th><th>Lost only</th><th>Mean shots</th><th>Median peak</th><th>Best shot ↗</th></tr></thead><tbody></tbody></table>
    <p class="hint baseline"></p></div>
    <div class="study-grid">
      <div class="panel usage"><div class="strip"><h2>Component use</h2><select aria-label="Heatmap bot"></select>
        <div class="switches"><button data-metric="active">Active %</button><button data-metric="hits">Hits</button></div></div>
        <div class="matrix-wrap"><table class="heat"></table></div><p class="heat-note hint"></p></div>
      <div class="reports">
        <div class="panel"><h2>Round survival</h2><div class="survival"></div></div>
        <div class="panel"><h2>Findings</h2><ul class="findings"></ul></div>
        <div class="panel"><h2>Split outcomes</h2><p class="hint">Replay the first winning and losing bots on the same seed.</p><div class="examples"></div></div>
      </div>
    </div>
  </div>`
  let data, params, metric='active', champion
  const picker=$('.usage select',root), form=$('form',root)
  function draw(frame,p,number) {
    data=frame;params=p
    $('.info',root).textContent=`${p.mode} / Seeds ${p.seed}–${p.seed+data.completed-1}`
    $('.results',root).hidden=false
    $('.export',root).disabled=false
    if(number===1) picker.innerHTML=p.bots.map(b=>`<option value="${b}">${title(b)}</option>`).join('')
    $('.scores tbody',root).innerHTML=data.bots.map((b,i)=>{
      const rate=b.wins/data.completed
      return `<tr><td>${title(b.bot)}</td><td><div class="rating"><i style="--value:${rate*100}%"></i>${percent(rate)}</div></td><td>${b.wins} / ${data.completed}</td>
        <td>${percent(b.low95)} – ${percent(b.high95)}</td><td>${i?b.gains:'—'}</td><td>${i?b.losses:'—'}</td>
        <td>${num(b.meanShots)}</td><td>${num(b.medianPeak)}</td>
        <td><button data-best="${i}" title="Replay seed ${b.peakSeed}">${num(b.peak)} ↗</button></td></tr>`
    }).join('')
    $('.baseline',root).textContent=`Won only / lost only compare each bot against ${title(p.bots[0])} on paired seeds. Wilson intervals apply to each win rate individually.`
    $('.findings',root).innerHTML=data.findings.map(str=>`<li>${safe(str)}</li>`).join('')
    $('.examples',root).innerHTML=data.examples.map((x,i)=>`<button data-example="${i}">#${x.seed} ↗</button>`).join('')||'No split outcomes yet.'
    heatmap()
    return `${data.completed} / ${p.count} matched seeds`
  }
  function heatmap(){
    if(!data)return
    const b=data.bots.find(x=>x.bot===picker.value)
    const active=metric==='active'
    const max=active?1:Math.max(1,...b.parts.flatMap(p=>p.hits))
    for(const button of $$('[data-metric]',root))button.setAttribute('aria-pressed',button.dataset.metric===metric)
    $('.heat',root).innerHTML=`<thead><tr><th>${title(b.bot)}</th>${roundNames.map(r=>`<th>${r}</th>`).join('')}</tr></thead>
      <tbody>${b.parts.map(part=>`<tr><td>${part.name}</td>${b.rounds.map((r,i)=>{
        if(!r.reached)return '<td class="absent">–</td>'
        const value=active?part.active[i]/r.reached:part.hits[i]
        const strength=Math.sqrt(value/max)
        const info=`${part.name} · R${pad(i+1)} · ${part.hits[i]} hits · active in ${part.active[i]} of ${r.reached} runs`
        return `<td style="--intensity:${strength}" class="${strength>.56?'lit':''}" title="${info}">${active?Math.round(value*100):value}</td>`
      }).join('')}</tr>`).join('')}</tbody>`
    $('.heat-note',root).textContent=active?'Share of entrants with at least one hit, rounded to a whole percent. A dash means no entrants.':
      'All activations including free repeats. A dash means no entrants. Each scale runs from zero to '+num(max)+'.'
    $('.survival',root).innerHTML=`<p class="hint">${title(b.bot)} · clears out of ${data.completed} starts</p>
      <div class="columns">${b.rounds.map((r,i)=>`<div title="${r.cleared} clears from ${r.reached} entrants · ${r.oneShot} one-shot clears">
       <b>${r.cleared}</b><i style="height:${r.cleared/data.completed*92}px"></i><span>${pad(i+1)}</span></div>`).join('')}</div>
       <p class="hint">${num(b.hits)} hits · ${num(b.dry)} dry passes · ${num(b.limited)} limited shots</p>`
  }
  function register(weights){
    champion=weights
    if(!$('[value=champion]',form)) $('.profiles',root).insertAdjacentHTML('beforeend',check('champion',false))
  }
  experiment(root,'balance',e=>{
    const bots=$$('input:checked',form).map(c=>c.value)
    if(!bots.length)throw new Error('Select a bot to test.')
    return {seed:+e.seed.value, mode:e.mode.value, count:+e.count.value,bots,champion:bots.includes('champion')?champion:undefined}
  },draw)
  picker.onchange=heatmap
  root.addEventListener('click',e=>{
    const {best,metric:m,example}=e.target.dataset
    if(m){metric=m;heatmap()}
    if(!data)return
    const {bots,mode,champion}=params
    if(best!=null) {
      const b=data.bots[best]
      replay({seed:b.peakSeed,a:b.bot,b:bots.find(k=>k!==b.bot)||'expert',mode,champion,peak:true})
    }
    if(example!=null){
      const x=data.examples[example]
      replay({seed:x.seed,a:x.winners[0],b:bots.find(k=>!x.winners.includes(k)),mode,champion})
    }
  })
  $('.export',root).onclick=()=>download(`balance-${params.mode}-${params.seed}.md`,report(data,params),'text/markdown')
  return {register, start:()=>form.requestSubmit(), compare(weights, seed, mode){
    if(form.elements.seed.disabled) return false
    register(weights)
    form.elements.mode.value=mode;form.elements.seed.value=seed;form.elements.count.value=32
    for(const input of $$('input[name=profile]',root))input.checked=['expert','champion'].includes(input.value)
    form.requestSubmit()
    return true
  }}
}
