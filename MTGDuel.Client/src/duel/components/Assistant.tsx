import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useDuel, useDuelActions } from '../store'
import type { AssistantEntry } from '../types'

/**
 * Debug: the assistant's pane, pulled out from the right edge by its handle (as Glyphotype's grammar agent is). The
 * player asks about the game (a log line, the bot's play, a ruling) and can have it file a bug report; it answers
 * from the match's own data and the source, through the local Claude Code CLI on the server.
 */
/** The model last picked, remembered in the browser and given to each match's assistant when its pane first opens. */
const MODEL = 'mtgduel.assistantModel'

export function AssistantPane() {
  const open = useDuel((s) => s.assistantOpen)
  const chat = useDuel((s) => s.assistant)
  const asking = useDuel((s) => s.asking)
  const actions = useDuelActions()
  const [unavailable, setUnavailable] = useState<string | null>(null)
  const [text, setText] = useState('')
  const end = useRef<HTMLDivElement>(null)
  const input = useRef<HTMLTextAreaElement>(null)
  const running = chat?.running ?? false
  const entries = chat?.entries ?? []
  const playtest = chat?.playtest ?? 'off'

  // Whether the server can run the assistant at all (the CLI installed and signed in), asked when the pane opens.
  useEffect(() => {
    if (!open) return
    let gone = false
    fetch('/api/assistant').then((r) => r.json()).then((x: { unavailable: string | null }) => { if (!gone) setUnavailable(x.unavailable) }).catch(() => {})
    input.current?.focus()
    return () => { gone = true }
  }, [open])
  // The model picked last time, for this match's assistant too: once, as the pane first opens (an assistant that's
  // never opened needs none).
  const modelApplied = useRef(false)
  useEffect(() => {
    if (!open || modelApplied.current) return
    modelApplied.current = true
    const saved = localStorage.getItem(MODEL)
    if (saved && saved !== chat?.model) actions.assistantModel(saved)
  }, [open, chat?.model, actions])
  const chooseModel = (model: string) => {
    localStorage.setItem(MODEL, model)
    actions.assistantModel(model)
  }
  const last = entries[entries.length - 1]
  useEffect(() => { void end.current?.scrollIntoView({ block: 'end' }) }, [entries.length, last?.text, last?.result, open])

  // While it's busy (playtesting above all), a message waits for it to stop.
  const send = async () => {
    if (!text.trim()) return
    if (await actions.assistantSend(text)) setText('')
  }

  return (
    <aside className={`assistant-pane ${open ? 'open' : ''}`} onClick={(e) => e.stopPropagation()} onContextMenu={(e) => e.stopPropagation()}>
      <button className={`assistant-handle ${running ? 'running' : ''}`} onClick={() => actions.openAssistant(!open)}
        title={open ? 'Put the assistant away' : 'Ask the assistant about the game, or have it file a report'}>
        <span className="assistant-icon">{open ? '›' : '✦'}</span>
        <span className="assistant-handle-label">Assistant</span>
      </button>
      <header className="assistant-header">
        <h3>Assistant</h3>
        <span className={`assistant-state ${running ? 'running' : ''}`}>{playtest === 'playing' ? 'playtesting…' : running ? 'working…' : playtest === 'paused' ? 'paused' : ''}</span>
        <select className="assistant-model" value={chat?.model ?? 'opus'} onChange={(e) => chooseModel(e.target.value)} title="The model it goes on with, from its next message">
          {[...new Set(['opus', 'sonnet', 'haiku', chat?.model ?? 'opus'])].map((m) => <option key={m} value={m}>{m}</option>)}
        </select>
        {chat && chat.costUsd > 0 ? <span className="assistant-cost" title="What this conversation's requests would cost at list prices">${chat.costUsd.toFixed(2)}</span> : null}
        <button className="link" disabled={running || entries.length === 0} onClick={actions.assistantReset} title="Start a new conversation, forgetting this one">new chat</button>
      </header>
      <div className="assistant-playtest">
        {playtest === 'playing'
          ? <button onClick={() => actions.assistantPlaytest('pause')} title="It stops at its next move; you can play, ask, then resume">⏸ Pause</button>
          : <button className="primary" disabled={!!unavailable} onClick={() => actions.assistantPlaytest('play')}
              title="The assistant plays your seat, watching for rules and bot bugs and filing reports (marked AI) as it finds them">
              ▶ {playtest === 'paused' ? 'Resume playtest' : 'Playtest'}
            </button>}
        {playtest !== 'off' ? <button onClick={() => actions.assistantPlaytest('stop')} title="End the playtest">■ Stop</button> : null}
        <label className="assistant-checkins" title="Off: while playtesting it stays quiet at the end of a stretch where nothing looked wrong, and speaks up only to report something. Takes effect from its next stretch.">
          <input type="checkbox" checked={chat?.checkIns ?? false} onChange={(e) => actions.assistantCheckIns(e.target.checked)} /> Check-ins
        </label>
        {chat?.queued ? <span className="assistant-queued">{chat.queued} message{chat.queued === 1 ? '' : 's'} waiting</span> : null}
      </div>
      <div className="assistant-entries">
        {unavailable ? <div className="assistant-entry error">{unavailable}</div> : null}
        {entries.length === 0 && !unavailable ? (
          <div className="assistant-empty">
            Ask about a log line, the bot&apos;s play, or a ruling. Use <b>Ask</b> on a log line to point at it. Say &quot;file a report&quot; to have it written up.
          </div>
        ) : null}
        {entries.map((entry, i) => <Entry key={i} entry={entry} />)}
        <div ref={end} />
      </div>
      <div className="assistant-compose">
        {asking.length > 0 ? (
          <div className="assistant-asking">
            {asking.map((x) => (
              <span key={x} className="assistant-chip" title={x}>
                {x.length > 60 ? x.slice(0, 60) + '…' : x}
                <button onClick={() => actions.unask(x)} title="Leave this out">×</button>
              </span>
            ))}
          </div>
        ) : null}
        <textarea ref={input} value={text} rows={3} placeholder={playtest === 'playing' ? 'Tell the playtester something; it reads it when it next stops' : running ? 'Answering… (a message now waits its turn)' : 'Ask about the game (Enter sends, Shift+Enter for a new line)'}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); void send() }
            if (e.key === 'Escape') { e.preventDefault(); actions.openAssistant(false) }
          }} />
        <div className="assistant-buttons">
          {running ? <button onClick={actions.assistantStop} title="Stop the reply under way (a playtest is paused)">Stop</button> : null}
          <button className="primary" disabled={!text.trim()} onClick={() => void send()}>Send</button>
        </div>
      </div>
    </aside>
  )
}

function Entry({ entry }: { entry: AssistantEntry }) {
  const [expanded, setExpanded] = useState(false)
  switch (entry.kind) {
    case 'person': return <div className="assistant-entry person">{entry.text}</div>
    case 'agent': return <div className={`assistant-entry agent ${entry.streaming ? 'streaming' : ''}`}><Markdown text={entry.text} /></div>
    case 'tool':
      return (
        <div className={`assistant-entry tool ${entry.failed ? 'failed' : ''} ${entry.result == null ? 'pending' : ''}`}>
          <button className="assistant-tool" onClick={() => setExpanded(!expanded)} title={entry.result == null ? 'Waiting for the result' : 'Show what it answered'}>
            <b>{entry.tool}</b> {entry.text}
          </button>
          {expanded && entry.result != null ? <pre className="assistant-result">{entry.result}</pre> : null}
        </div>
      )
    default: return <div className={`assistant-entry ${entry.kind}`}>{entry.text}</div>
  }
}

/** Enough Markdown for the agent's answers: headings, lists, code blocks, and bold, italic and code within lines. */
export function Markdown({ text }: { text: string }) {
  const blocks: ReactNode[] = []
  const lines = text.replace(/\r\n/g, '\n').split('\n')
  let i = 0
  while (i < lines.length) {
    const line = lines[i]
    if (line.startsWith('```')) {
      const code: string[] = []
      for (i++; i < lines.length && !lines[i].startsWith('```'); i++) code.push(lines[i])
      i++
      blocks.push(<pre key={blocks.length}><code>{code.join('\n')}</code></pre>)
    } else if (/^#{1,6}\s/.test(line)) {
      blocks.push(<p key={blocks.length} className="md-heading">{inline(line.replace(/^#+\s*/, ''))}</p>)
      i++
    } else if (/^\s*([-*]|\d+\.)\s/.test(line)) {
      const ordered = /^\s*\d+\./.test(line)
      const items: string[] = []
      for (; i < lines.length && /^\s*([-*]|\d+\.)\s/.test(lines[i]); i++) items.push(lines[i].replace(/^\s*([-*]|\d+\.)\s+/, ''))
      const children = items.map((x, k) => <li key={k}>{inline(x)}</li>)
      blocks.push(ordered ? <ol key={blocks.length}>{children}</ol> : <ul key={blocks.length}>{children}</ul>)
    } else if (!line.trim()) {
      i++
    } else {
      const para: string[] = []
      for (; i < lines.length && lines[i].trim() && !/^(```|#{1,6}\s|\s*([-*]|\d+\.)\s)/.test(lines[i]); i++) para.push(lines[i])
      blocks.push(<p key={blocks.length}>{inline(para.join('\n'))}</p>)
    }
  }
  return <>{blocks}</>
}

function inline(text: string): ReactNode[] {
  const parts: ReactNode[] = []
  const pattern = /(`[^`]+`|\*\*[^*]+\*\*|\*[^*\s][^*]*\*)/g
  let at = 0
  for (const m of text.matchAll(pattern)) {
    if (m.index > at) parts.push(text.slice(at, m.index))
    const t = m[0]
    parts.push(t.startsWith('`') ? <code key={m.index}>{t.slice(1, -1)}</code>
      : t.startsWith('**') ? <b key={m.index}>{t.slice(2, -2)}</b>
        : <i key={m.index}>{t.slice(1, -1)}</i>)
    at = m.index + t.length
  }
  if (at < text.length) parts.push(text.slice(at))
  return parts
}
