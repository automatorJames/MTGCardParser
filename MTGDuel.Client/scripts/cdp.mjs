// A tiny driver for a headless Chrome, for looking at the duel screen from scripts (and agents):
//
//   chrome --headless=new --remote-debugging-port=9333 --window-size=1920,1080 --user-data-dir=<dir>   (once, in the background)
//   node scripts/cdp.mjs goto http://localhost:5380/#/match/<id>/0
//   node scripts/cdp.mjs eval "document.querySelectorAll('.card').length"
//   node scripts/cdp.mjs click ".prompt-buttons .primary"
//   node scripts/cdp.mjs mouse ".hand .card" "L+ R+ ? L- ? R-"   (real presses and releases; ? prints what $PROBE evaluates to)
//   node scripts/cdp.mjs drag "100,200 400,500" [shift]   (a left-button drag in steps, from one point to the other)
//   node scripts/cdp.mjs shot out.png [waitMs]
//
// Every command acts on the first page tab. Needs Node 22+ (global WebSocket).

const port = process.env.CDP_PORT ?? 9333
const [command, arg, extra] = process.argv.slice(2)

const targets = await (await fetch(`http://127.0.0.1:${port}/json`)).json()
let page = targets.find((t) => t.type === 'page')
if (!page) page = await (await fetch(`http://127.0.0.1:${port}/json/new?about:blank`, { method: 'PUT' })).json()

const ws = new WebSocket(page.webSocketDebuggerUrl)
await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject })
let id = 0
const pending = new Map()
ws.onmessage = (e) => {
  const msg = JSON.parse(e.data)
  if (msg.id && pending.has(msg.id)) {
    pending.get(msg.id)(msg)
    pending.delete(msg.id)
  }
}
const send = (method, params = {}) => new Promise((resolve) => {
  const n = ++id
  pending.set(n, resolve)
  ws.send(JSON.stringify({ id: n, method, params }))
})
const sleep = (ms) => new Promise((r) => setTimeout(r, ms))
const evaluate = async (expression) => {
  const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })
  if (r.result?.exceptionDetails) throw new Error(r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text)
  return r.result?.result?.value
}

try {
  switch (command) {
    case 'goto':
      await send('Page.enable')
      await send('Page.navigate', { url: arg })
      await sleep(Number(extra ?? 2500))
      console.log(await evaluate('document.title'))
      break
    case 'eval':
      console.log(JSON.stringify(await evaluate(arg), null, 1))
      break
    case 'click': {
      // Clicks the element's centre with real mouse events (React sees them as a user's).
      const box = await evaluate(`(() => { const el = document.querySelector(${JSON.stringify(arg)}); if (!el) return null; const r = el.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 } })()`)
      if (!box) throw new Error(`nothing matches ${arg}`)
      for (const type of ['mouseMoved', 'mousePressed', 'mouseReleased'])
        await send('Input.dispatchMouseEvent', { type, x: box.x, y: box.y, button: 'left', clickCount: 1 })
      await sleep(Number(extra ?? 600))
      console.log(`clicked ${arg} at ${Math.round(box.x)},${Math.round(box.y)}`)
      break
    }
    case 'mouse': {
      // Presses and releases at the element's centre through Chrome's input pipeline, so chords behave as a real mouse's
      // do: "L+" presses left, "R-" releases right, "?" evaluates process.env.PROBE and prints it.
      const box = await evaluate(`(() => { const el = document.querySelector(${JSON.stringify(arg)}); if (!el) return null; const r = el.getBoundingClientRect(); return { x: r.left + r.width / 2, y: r.top + r.height / 2 } })()`)
      if (!box) throw new Error(`nothing matches ${arg}`)
      const bit = { L: 1, R: 2 }
      const name = { L: 'left', R: 'right' }
      let held = 0
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: box.x, y: box.y })
      for (const step of (extra ?? '').split(/\s+/).filter(Boolean)) {
        if (step === '?') { console.log(JSON.stringify(await evaluate(process.env.PROBE ?? 'null'))); continue }
        const [b, sign] = [step[0], step[1]]
        held = sign === '+' ? held | bit[b] : held & ~bit[b]
        await send('Input.dispatchMouseEvent', { type: sign === '+' ? 'mousePressed' : 'mouseReleased', x: box.x, y: box.y, button: name[b], buttons: held, clickCount: 1 })
        await sleep(150)
      }
      break
    }
    case 'drag': {
      const [[x1, y1], [x2, y2]] = arg.split(' ').map((p) => p.split(',').map(Number))
      const modifiers = extra === 'shift' ? 8 : 0
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: x1, y: y1, modifiers })
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: x1, y: y1, button: 'left', buttons: 1, clickCount: 1, modifiers })
      for (let i = 1; i <= 10; i++)
        await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: x1 + ((x2 - x1) * i) / 10, y: y1 + ((y2 - y1) * i) / 10, button: 'left', buttons: 1, modifiers })
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: x2, y: y2, button: 'left', buttons: 0, clickCount: 1, modifiers })
      await sleep(300)
      break
    }
    case 'key':
      for (const type of ['keyDown', 'keyUp']) await send('Input.dispatchKeyEvent', { type, key: arg, code: arg, windowsVirtualKeyCode: { F2: 113, F4: 115, F6: 117, Enter: 13, Escape: 27 }[arg] ?? 0 })
      await sleep(Number(extra ?? 600))
      break
    case 'shot': {
      await sleep(Number(extra ?? 0))
      const r = await send('Page.captureScreenshot', { format: 'png' })
      const { writeFileSync } = await import('node:fs')
      writeFileSync(arg, Buffer.from(r.result.data, 'base64'))
      console.log(`wrote ${arg}`)
      break
    }
    default:
      console.log('commands: goto <url> [ms] | eval <js> | click <selector> [ms] | mouse <selector> <steps> | drag "x1,y1 x2,y2" [shift] | key <F2|Enter|...> [ms] | shot <file.png> [ms]')
  }
} finally {
  ws.close()
}
