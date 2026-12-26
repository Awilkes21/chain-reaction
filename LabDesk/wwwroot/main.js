import { $, $$ } from './shared.js'
import { bench } from './bench.js'
import { balance } from './balance.js'
import { evolution } from './evolution.js'
import { playtests } from './playtests.js'

$('#guide').onclick=()=>$('dialog').showModal()
try {
  const catalog = await (await fetch('/api/catalog')).json()
  const live = bench($('#bench'), catalog)
  function replay(args) {
    location.hash = 'bench'
    live.start(args)
    window.scrollTo(0,0)
  }
  const study=balance($('#balance'), catalog, replay)
  playtests($('#playtests'), catalog, replay)
  const opened = new Set()
  const train=evolution($('#evolution'), catalog, (model,seed,mode)=>{
    if(!study.compare(model,seed,mode))return false
    live.register(model)
    opened.add('balance')
    location.hash='balance'
    window.scrollTo(0,0)
    return true
  })
  $('#connection').hidden = true
  function route() {
    let page = location.hash.slice(1)
    if (!['bench','balance','evolution','playtests'].includes(page)) page = 'bench'
    for (const link of $$('nav a')) {
      const selected = link.dataset.view === page
      $('#'+link.dataset.view).hidden = !selected
      if (selected) link.setAttribute('aria-current','page')
      else link.removeAttribute('aria-current')
    }
    live.visible(page === 'bench')
    window.scrollTo(0,0)
    if(!opened.has(page)) {
      opened.add(page)
      if(page==='balance') study.start()
      if(page==='evolution') train()
    }
  }
  window.addEventListener('hashchange', route)
  route()
} catch (error) {
  $('#connection').hidden = false
  $('#connection').textContent = 'Could not start Lab. Refresh after restarting the local server. ' + error.message
  $('.system').textContent = 'Offline'
}
