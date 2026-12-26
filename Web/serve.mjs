// Loopback preview of a static publish. No game commands or persistent state.
import { createServer } from 'node:http'
import { existsSync, readFileSync, statSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { extname, join } from 'node:path'

const root = fileURLToPath(new URL('./bin/Release/net10.0/publish/wwwroot/', import.meta.url))
const source = fileURLToPath(new URL('./wwwroot/', import.meta.url))
const dev = process.argv.includes('--dev')
const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.wasm': 'application/wasm',
  '.json': 'application/json', '.css': 'text/css', '.svg': 'image/svg+xml', '.woff2': 'font/woff2' }
if (!existsSync(join(root, '_framework/dotnet.js'))) throw Error('Run npm run build first.')
export const server = createServer((req, res) => {
  const name = req.url.split('?')[0].slice(1) || 'index.html'
  const mime = types[extname(name)]
  const framework = name.startsWith('_framework/')
  const path = join(dev && !framework ? source : root, name)
  if (!mime || !/^(?:_framework\/)?[\w.-]+$/.test(name) || !existsSync(path) || !statSync(path).isFile()) {
    res.writeHead(404).end()
    return
  }
  const accept = req.headers['accept-encoding'] || ''
  const encoding = /\bbr\b/.test(accept) && existsSync(path+'.br') ? 'br'
    : /\bgzip\b/.test(accept) && existsSync(path+'.gz') ? 'gzip' : ''
  const file = path + (encoding === 'gzip' ? '.gz' : encoding ? '.br' : '')
  const info = statSync(file)
  const tag = '"' + info.size + '-' + info.mtimeMs + '"'
  res.setHeader('Vary', 'Accept-Encoding')
  res.setHeader('ETag', tag)
  res.setHeader('Cache-Control', framework && /\.[a-z0-9]{10}\./.test(name) ? 'public, max-age=31536000, immutable' : 'no-cache')
  if (req.headers['if-none-match'] === tag) return res.writeHead(304).end()
  if (encoding) res.setHeader('Content-Encoding', encoding)
  res.setHeader('Content-Type', mime)
  res.setHeader('Content-Length', info.size)
  res.end(readFileSync(file))
})
server.listen(Number(process.env.PORT || 39709), '127.0.0.1', () => console.log('http://127.0.0.1:' + server.address().port))
