// Disposable, loopback-only reader and synthetic collector for check.mjs --online.
import { createServer } from 'node:http'
import { randomBytes } from 'node:crypto'
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { fileURLToPath } from 'node:url'

export async function collectorFixture() {
  const token = randomBytes(32).toString('hex')
  const fixture = { requests: [], token, reply: null }
  const server = createServer((req,res)=>{
    fixture.requests.push(req.url)
    if (req.headers.authorization !== 'Bearer '+token || !fixture.reply) {
      res.writeHead(401).end(token)
      return
    }
    res.writeHead(200,{'Content-Type':'application/json'}).end(JSON.stringify(fixture.reply))
  })
  server.listen(0,'127.0.0.1')
  await once(server,'listening')
  const origin = 'http://127.0.0.1:'+server.address().port
  const file = fileURLToPath(new URL('./bin/Release/net10.0/LabDesk.dll',import.meta.url))
  const lab = spawn('dotnet',[file],{
    env:{...process.env,CHAIN_TELEMETRY_URL:origin,CHAIN_LAB_TOKEN:token},
    windowsHide:true,stdio:['ignore','pipe','inherit']
  })
  fixture.close = ()=>{
    lab.kill()
    server.close()
    server.closeAllConnections()
  }
  try {
    await new Promise((resolve,reject)=>{
      const timeout=setTimeout(()=>reject(new Error('Lab startup timed out')),15000)
      lab.once('error',reject)
      lab.once('exit',()=>{clearTimeout(timeout);reject(new Error('Could not start isolated Lab on port 4972'))})
      lab.stdout.on('data',data=>{
        if(data.toString().includes('Chain Reaction Lab')) {clearTimeout(timeout);resolve()}
      })
    })
    return fixture
  } catch(e) {
    fixture.close()
    throw e
  }
}
