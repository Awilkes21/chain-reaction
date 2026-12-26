import { $, action, settings, numeric, experiment, num, percent, download, safe } from './shared.js'

function chart(frames, p, metric) {
  const width=820, left=66, top=20, height=164
  const x=i=>left+(width-left-27)*i/Math.max(1,frames.length-1)
  const y=v=>top+(1-v)*height
  const limit=metric==='progress'?9:metric==='speed'?18:1
  const format=n=>metric==='wins'?percent(n):num(n)
  const guide=[0,.25,.5,.75,1].map(n=>`<path d="M${left} ${y(n)}H${width-13}"/><text x="${left-13}" y="${y(n)+5}" text-anchor="end">${format(n*limit)}</text>`).join('')
  const series=(key,denom)=>{
    const values=frames.map(f=>f[key][metric]/denom/(metric==='progress'?1000:1))
    const points=values.map((v,i)=>[x(i),y(v/limit)])
    return `<g class="${key}"><polyline points="${points.map(pt=>pt.join(',')).join(' ')}"/>
      ${points.map(([xx,yy],i)=>`<circle cx="${xx}" cy="${yy}" r="${key==='training'?5:3.5}"><title>Generation ${i+1} · ${key} · ${format(values[i])}</title></circle>`).join('')}</g>`
  }
  return `<svg class="trend" viewBox="0 0 820 226" role="img" aria-label="Training and validation ${metric} by generation">
    ${guide}${series('training',p.batch)}${series('validation',p.validation)}
    ${frames.map((f,i)=>`<text x="${x(i)}" y="212" text-anchor="middle">G${i+1}</text>`).join('')}</svg>`
}

function tree(frames,p,selected) {
  const dy=62,dx=70,w=102+dx*p.population,h=32+dy*frames.length
  const x=id=>118+((id-1)%p.population)*dx
  const y=id=>47+Math.floor((id-1)/p.population)*dy
  const all=frames.flatMap(f=>f.candidates)
  const lineage=new Set([selected])
  for(const c of [...all].reverse()) if(lineage.has(c.id)) c.parents.forEach(id=>lineage.add(id))
  const edges=[],nodes=[]
  for (const f of frames) {
    nodes.push(`<text x="16" y="${y(f.leaderId)+5}">G${f.generation}</text>`)
    for(const c of f.candidates){
      const xx=x(c.id),yy=y(c.id)
      const champion=f.championId===c.id, leader=f.leaderId===c.id
      for(const parent of c.parents){
        const bend=f.generation===1?9:yy-31
        const d=`M${x(parent)} ${y(parent)} C${x(parent)} ${bend},${xx} ${bend},${xx} ${yy}`
        edges.push(`<path class="${lineage.has(c.id)?'ancestor':''} ${c.carried?'carry':''}" d="${d}"/>`)
      }
      const info=`Candidate ${c.id} · ${c.wins} wins ${champion?'· champion':''} ${leader?'· batch leader':''}`
      nodes.push(`<g data-node="${c.id}" tabindex="0" role="button" aria-label="${info}" aria-pressed="${selected===c.id}" transform="translate(${xx} ${yy})">
      <title>${info}</title><circle class="person ${champion?'champ':''}" r="19"/>
      ${leader?'<circle class="leader" r="22"/>':''}
      <text y="5" text-anchor="middle">${c.id}</text></g>`)
    }
  }
  return `<svg class="tree" style="min-width:${w}px" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}" aria-label="Candidate family tree">${edges.join('')}${nodes.join('')}</svg>`
}

export function evolution(root, catalog, compare) {
  root.innerHTML=`<form class="setup training-form">
      ${settings(catalog,9,'Redline',4290917295)}
      ${numeric('population','Population',6,4,16)}
      ${numeric('batch','Batch size',4,1,32)}
      ${numeric('validation','Validation',8,1,64)}
      ${numeric('generations','Generations',6,1,20)}
      ${action('Train')}
    </form>
    <div class="runhead"><h2>Evolution</h2><span class="info label"></span><span class="progress" role="status"></span></div>
    <div class="evo-body" hidden>
      <div class="panel graph"><div class="strip"><select aria-label="Training metric"><option value="wins">Win rate</option><option value="progress">Mean rounds</option><option value="speed">Mean spare shots</option></select><span class="key blue">Batch leader</span><span class="key orange">Validation champion</span></div><div class="plot"></div>
        <p class="hint">Each generation uses fresh training seeds. The validation seeds stay fixed. Ties favor quota progress, then unused shots.</p></div>
      <div class="panel graduate"></div>
      <div class="panel ancestry"><div class="strip"><h2>Family tree</h2><span class="key orange">Champion</span><span class="key blue">Batch leader</span></div>
        <div class="tree-wrap"></div>
        <p class="hint">Select a candidate to trace its parents. Solid links show breeding. Dashed links carry an unchanged model forward. The first generation starts from Expert.</p></div>
      <div class="panel traits"></div>
      <div class="panel tablewrap generations"><table><thead><tr><th>Generation</th><th>Batch seeds</th><th>Leader</th><th>Training wins</th><th>Champion</th><th>Validation wins</th><th>Promotion</th></tr></thead><tbody></tbody></table></div>
    </div>`
  const wrap=$('.tree-wrap',root)
  let frames=[],params,selected,track=true
  const metric=$('.graph select',root)
  function plot() { $('.plot',root).innerHTML=chart(frames,params,metric.value) }
  metric.onchange=plot
  function details(){
    const f=frames[Math.floor((selected-1)/params.population)]
    const c=f.candidates.find(c=>c.id===selected)
    const parent=c.parents.length?c.parents.map(id=>'#'+id).join(' + '):'Expert'
    $('.traits',root).innerHTML=`<h2>Candidate #${selected}</h2>
      <div class="readings"><div>Gen<b>${f.generation}</b></div><div>Parents<b>${parent}</b></div><div>Batch wins<b>${c.wins}/${params.batch}</b></div></div>
      <p class="explain">${c.carried?'Survived unchanged':c.parents.length?'Bred from '+parent:'Original Expert weights'} · ${num(c.progress/1000/params.batch)} rounds of progress per run · ${c.speed} unused shots on cleared rounds</p>
      <h4>Weight changes from Expert</h4>
      <ul class="genes">${c.changes.split(', ').map(s=>`<li>${safe(s.replace(' -> ',' → '))}</li>`).join('')}</ul>
      <button class="follow">Follow champion</button>`
    $('.follow',root).onclick=()=>{track=true;drawTree(frames.at(-1).championId)}
  }
  function drawTree(id){
    selected=id
    wrap.innerHTML=tree(frames,params,selected)
    if(track)wrap.scrollTop=wrap.scrollHeight
    details()
  }
  function pick(e) {
    const node=e.target.closest('[data-node]')
    if(!node)return
    track=false
    drawTree(+node.dataset.node)
    if(e.type==='keydown') $(`[data-node="${selected}"]`,wrap).focus({preventScroll:true})
  }
  wrap.onclick=pick
  wrap.onkeydown=e=>{if(['Enter',' '].includes(e.key)){e.preventDefault();pick(e)}}
  experiment(root,'train',e=>({
    seed:+e.seed.value, mode:e.mode.value, population:+e.population.value,
    batch:+e.batch.value, validation:+e.validation.value, generations:+e.generations.value
  }),(f,p,n)=>{
    if(n===1){params=p;frames=[];track=true}
    frames.push(f)
    $('.info',root).textContent=`${p.mode} / seed ${p.seed} / ${p.population} candidates`
    $('.evo-body',root).hidden=false
    plot()
    const model=JSON.parse(f.checkpoint)
    const heldOut=p.seed+4000000
    $('.graduate',root).innerHTML=`<h2>Champion #${f.championId}</h2>
      <div class="validation-score">${percent(f.validation.wins/p.validation)}<span>${f.validation.wins} / ${p.validation} validation wins</span></div>
      <p class="hint">${frames.filter(g=>g.promoted).length} promotions · validation seeds ${f.validationStart}–${f.validationStart+p.validation-1}</p>
      <div class="buttons"><button class="compare">Test vs Expert ↗</button>
      <button class="checkpoint">↓ Checkpoint</button></div>
      <p class="hint">Compare on 32 separate seeds from ${heldOut}. Download this generation to resume in the CLI.</p>
      <p class="compare-message" role="status"></p>`
    $('.checkpoint',root).onclick=()=>download(`lab-${p.seed}-g${f.generation}.json`,f.checkpoint,'application/json')
    $('.compare',root).onclick=()=>{
      if(!compare(model.Champion,heldOut,p.mode))$('.compare-message',root).textContent='Stop the active balance study before testing.'
    }
    drawTree(track?f.championId:selected)
    $('.generations tbody',root).innerHTML=frames.map(g=>`<tr><td>G${g.generation}</td>
      <td>${g.batchStart}–${g.batchStart+p.batch-1}</td><td>#${g.leaderId}</td>
      <td>${g.training.wins} / ${p.batch}</td><td>#${g.championId}</td>
      <td>${g.validation.wins} / ${p.validation}</td><td>${g.promoted?'Promoted':'Retained'}</td></tr>`).join('')
    return `${n} / ${p.generations} generations`
  })
  return ()=>$('form',root).requestSubmit()
}
