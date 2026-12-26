import {num, safe, pad} from './shared.js'

export const socket = s => s < 0 ? 'IN' : s >= 14 ? 'Σ' : s >= 12 ? 'OUT '+(s === 12 ? 'A':'B') : 'AB'[s%2]+(1+Math.floor(s/2))
export const cell = c => [c.trait,c.bond,c.etch !== 'None' ? c.etch : '',c.value].filter(v=>v||v===0).join(' ')
export const signed = n => (n > 0 ? '+' : '') + num(n)
const tones = {Fork:'blue',Relay:'blue',Bus:'blue',Dynamo:'green',Tap:'green',Turbine:'green',Lens:'violet',Dice:'violet',Rectifier:'violet',Gate:'violet',Gain:'orange',Fuse:'orange'}
export const tone = part => tones[part] || 'amber'
const x = s => s < 0 ? 35 : s >= 12 ? 709 : 105 + Math.floor(s/2)*106
const y = s => 59 + (s&1)*99
const svgText = (x,y,cls,label) => `<text x="${x}" y="${y}" class="${cls}">${safe(label)}</text>`

function module(s,chip,part,frame) {
  const hot = frame.hotSlot === s
  const label = socket(s)
  if (!chip) return `<g transform="translate(${x(s)} ${y(s)})">
    <rect class="empty" x="-38" y="-38" width="76" height="76" rx="3"/>
    <path d="M-38 0 H38 M-7 -5 l5 5 -5 5 M3 -5 l5 5 -5 5" class="pass"/>
    ${svgText(0,26,'emptyname',label)}
  </g>`
  const glyph = chip.tripped ? 'OFF' : ['Vault','Delay'].includes(chip.kind) && chip.hits ? num(chip.memory)
    : chip.kind==='Coil' ? '+' + 3*(chip.hits+1) : part.mark
  const count = frame.activations?.[s]
  const behavior = count == null ? `tabindex="0" role="button" aria-label="Inspect ${label} ${part.name}"`
    : `role="img" aria-label="${label} ${part.name}, ${count} hits"`
  return `<g class="unit ${tone(chip.kind)}${count ? ' fired' : ''}" data-slot="${s}" ${behavior}
    transform="translate(${x(s)} ${y(s)})">
    <title>${label} · ${safe(part.name)} — ${safe(part.detail)}</title>
    <rect class="rim" x="-42" y="-43" width="84" height="86" rx="3"/>
    <rect class="unit-body" x="-38" y="-39" width="76" height="78" rx="2"/>
    <rect class="cap" x="-35" y="-36" width="70" height="19"/>
    ${svgText(0,-22,'partname',part.name.toUpperCase())}
    <rect x="-30" y="-13" width="60" height="29" fill="#13191e" rx="1"/>
    ${svgText(0,9,'mark',count == null ? glyph : chip.tripped ? 'OFF' : count+'×')}
    <circle class="led" cx="-27" cy="27" r="4"/>
    ${svgText(0,31,'socket',label)}
    <path class="jack" d="${chip.kind==='Fork'?'M17 28h4l6 -5m-6 5 6 5':chip.cross?'M17 23l11 9m-11 0 11-9':'M16 28h11m-4-4 5 4-5 4'}"/>
    ${hot?'<circle cx="28" cy="-27" r="4" fill="#ec3f22"/>':''}
    <circle class="port" r="5" cx="-38"/><circle class="port" r="5" cx="38"/>
  </g>`
}

function cable(a,b,live) {
  const left = x(a)+(a<0 ? 7 : 38), right = x(b)-(b>=12 ? 7 : 38)
  const d = `M${left} ${y(a)} C${left+20} ${y(a)+5},${right-20} ${y(b)+5},${right} ${y(b)}`
  return `<g class="cable ${live?'connected':''}" data-path="${a}/${b}">
    <path d="${d}" class="sheath"/><path class="strand" d="${d}"/>
  </g>`
}

export function rack(f, parts) {
  const wires = new Map(), active = new Set()
  for(let a=-2;a<12;a++) {
    const p = f.rack.board[a]
    const b = p?.cross && !p.tripped ? ((a+2)^1) : a+2
    wires.set(a+'/'+b,[a,b])
    if(p?.kind==='Fork' && !p.tripped) wires.set(a+'/'+(b^1),[a,b^1])
  }
  for(const e of f.result?.events || []) if(e.kind==='Travel') {
    const k = e.from+'/'+e.slot
    wires.set(k,[e.from,e.slot])
    active.add(k)
  }
  const label = f.activations ? 'Recorded machine and hits per socket' : 'Two tracks of six sockets. Select a component to inspect it.'
  return `<svg class="machine" viewBox="0 0 744 218" aria-label="${label}">
    ${[...wires.entries()].map(([k,[a,b]])=>cable(a,b,active.has(k))).join('')}
    ${[-2,-1,12,13].map(s=>`<g class="terminal ${s<0 && f.rack.track===s+2?'primary-in':''}">
      ${svgText(x(s),y(s)-19,'inout',s<0?'IN '+ 'AB'[s+2]:'OUT')}
      <circle class="jack-ring" cx="${x(s)}" cy="${y(s)}" r="11"/><circle class="port" cx="${x(s)}" cy="${y(s)}" r="6"/>
      ${svgText(x(s),y(s)+30,s<0?'readout':'readout outlet','')}
    </g>`).join('')}
    ${f.rack.board.map((p,i)=>module(i,p,parts[p?.kind],f)).join('')}
    <g class="packets"></g>
  </svg>`
}

// Reuse the C# timing exported with each shot. Reconstruct the visible state
// from a time, so dragging the replay backward never runs the AI again.
export function animate(root,f,t) {
  const progress = Math.min(1,t/f.duration)
  root.style.setProperty('--progress',progress*100+'%')
  const hits = new Map(), paths = new Map()
  const outlets=[0,0]
  let energy=f.energyBefore, score=0, count=0
  f.result.events.forEach((e,i)=>{
    const {at,launch}=f.timing[i]
    if(e.kind==='Travel' && launch<=t && t<at) {
      const id=e.from+'/'+e.slot
      if(!paths.has(id)) paths.set(id,(t-launch)/(at-launch))
    }
    if(at>t) return
    if(e.kind==='Output') outlets[e.slot-12]+=e.points
    if(e.kind==='Hit'||e.kind==='Bypass') hits.set(e.slot,{e,at})
    if(e.kind==='Hit') count++
    energy=e.energy
    score+=e.points
  })
  for(const item of root.querySelectorAll('.unit')) {
    const h=hits.get(+item.dataset.slot)
    item.classList.toggle('fired',!!h)
    item.classList.toggle('dry',h?.e.kind==='Bypass')
    item.classList.toggle('strike',!!h && t-h.at<.21)
    const mark=item.querySelector('.mark')
    mark.dataset.idle ??= mark.textContent
    const label=h ? h.e.kind==='Bypass' ? 'DRY' : num(h.e.after) : mark.dataset.idle
    if(mark.textContent!==label) {
      mark.textContent=label
      mark.style.fontSize=Math.min(22,92/label.length)+'px'
    }
  }
  let packets=''
  for(const [id,u] of paths){
    const p=root.querySelector(`[data-path="${id}"] .strand`)
    const pos=p.getPointAtLength(u*p.getTotalLength())
    packets+=`<circle cx="${pos.x}" cy="${pos.y}" r="10" fill="var(--bot)" opacity=".3"/><circle cx="${pos.x}" cy="${pos.y}" r="5" fill="#fffde6"/>`
  }
  root.querySelector('.packets').innerHTML=packets
  root.querySelectorAll('.outlet').forEach((el,i)=>{
    const text=num(outlets[i])
    if(el.textContent!==text){
      el.textContent=text
      el.style.fontSize=Math.min(14,92/text.length)+'px'
    }
  })
  const value=(sel,n)=>{const el=root.querySelector(sel);if(el.textContent!==n)el.textContent=n}
  value('.read-score',signed(score))
  value('.read-hits',pad(count))
  value('.read-energy',num(energy)+'E')
  value('.read-total',num(f.total-f.result.score+score))
  value('.read-points',num(f.pointsBefore+score))
  root.style.setProperty('--quota',Math.min(100,100*(f.pointsBefore+score)/f.quota)+'%')
}
