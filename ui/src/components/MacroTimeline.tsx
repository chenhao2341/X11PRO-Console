import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react'
import type { CSSProperties } from 'react'
import { Crosshair, Keyboard, Mouse, Pause, Play, Timer, TriangleAlert } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { useInterfaceMotion } from '../lib/interfaceMotion'
import { projectMacroTimeline, type MacroTimelineItem } from '../types/driver'
import { Button, ObsidianInput } from './ui/Controls'

const lanes = [
  { id: 'keyboard', label: '键盘', Icon: Keyboard },
  { id: 'wait', label: '等待', Icon: Timer },
  { id: 'mouse', label: '鼠标', Icon: Mouse },
  { id: 'unknown', label: '未识别', Icon: TriangleAlert },
] as const
const format = new Intl.NumberFormat('zh-CN')

type Bucket = { items: MacroTimelineItem[]; start: number; end: number }
function placeItems(items: MacroTimelineItem[], range: number) {
  const result = new Map<string, Bucket>()
  for (const item of items) {
    const key = item.lane + ':' + Math.floor(100 * item.elapsedMs / range)
    const end = item.elapsedMs + (item.waitMs ?? 0)
    const bucket = result.get(key)
    if (bucket) {
      bucket.items.push(item)
      bucket.end = Math.max(bucket.end, end)
    } else result.set(key, { items: [item], start: item.elapsedMs, end })
  }
  return [...result.values()]
}

export function MacroTimeline({ lines, selected, select }: {
  lines: string[]
  selected: number
  select: (index: number) => void
}) {
  const { items, explicitWaitMs } = useMemo(() => projectMacroTimeline(lines), [lines])
  const range = Math.max(explicitWaitMs, 1)
  const buckets = useMemo(() => placeItems(items, range), [items, range])
  const [cursor, setCursor] = useState<number | null>(null)
  const [preview, setPreview] = useState<number | null>(null)
  const motionEnabled = useInterfaceMotion()
  const selectedMs = items.find((item) => item.index === selected)?.elapsedMs ?? 0
  const cursorMs = Math.min(explicitWaitMs, cursor ?? selectedMs)
  const speed = Math.max(1, Math.ceil(explicitWaitMs / 16000))
  const ticks = explicitWaitMs > 0 ? 5 : 1

  useEffect(() => {
    if (preview === null) return
    if (!motionEnabled) {
      setPreview(null)
      return
    }
    const started = performance.now()
    let frame = 0
    function advance(now: number) {
      const next = Math.min(explicitWaitMs, Math.round((preview ?? 0) + (now - started) * speed))
      setCursor(next)
      if (next < explicitWaitMs) frame = requestAnimationFrame(advance)
      else setPreview(null)
    }
    frame = requestAnimationFrame(advance)
    return () => cancelAnimationFrame(frame)
  }, [preview, explicitWaitMs, speed, motionEnabled])

  return <section className="timeline" aria-label="累计等待时间轴">
    <header className="timeline-toolbar">
      <strong>序列时间轴</strong>
      <Button size="xs" aria-label={preview === null ? '预览时间轴' : '暂停时间轴预览'}
        title={motionEnabled ? '仅预览时间位置' : '可拖动刻度查看时间位置'} disabled={!explicitWaitMs || !motionEnabled}
        onClick={() => {
          if (preview !== null) setPreview(null)
          else setPreview(cursorMs >= explicitWaitMs ? 0 : cursorMs)
        }}>
        {preview === null ? <Play size={13} /> : <Pause size={13} />}
      </Button>
      <Button type="button" size="xs" variant="ghost" aria-label="回到选中动作" title="回到选中动作"
        disabled={selected < 0 || (cursor === null && preview === null)}
        onClick={() => { setPreview(null); setCursor(null) }}><Crosshair size={13} /></Button>
      <span className="font-mono-num timeline-readout">
        {format.format(cursorMs)} / {format.format(explicitWaitMs)} ms{speed > 1 && ' · ' + speed + '×'}
      </span>
    </header>
    <div className="timeline-grid">
      <div className="timeline-titles">
        <span>等待 ms</span>
        {lanes.filter((lane) => lane.id !== 'unknown' || items.some((item) => item.lane === 'unknown'))
          .map(({ id, label, Icon }) => <span key={id}><Icon size={12} />{label}</span>)}
      </div>
      <div className="timeline-tracks">
        <div className="timeline-ruler">
          {Array.from({ length: ticks }, (_, i) => <span key={i} style={{ left: (i / 4 * 100) + '%' }}>
            {format.format(Math.round(explicitWaitMs * i / 4))}
          </span>)}
          <input type="range" aria-label="累计等待位置" min={0} max={range} step={1} disabled={explicitWaitMs === 0}
            value={cursorMs} onChange={(ev) => { setPreview(null); setCursor(Number(ev.target.value)) }} />
        </div>
        {lanes.filter((lane) => lane.id !== 'unknown' || items.some((item) => item.lane === 'unknown')).map(({ id }) =>
          <div key={id} className="timeline-lane" data-lane={id}>
            {buckets.filter((bucket) => bucket.items[0].lane === id).map(({ items: members, start, end }) => {
              const found = members.findIndex((item) => item.index === selected)
              const active = found !== -1
              const next = members[(found + 1) % members.length]
              const eventName = next.label.replace(/^[^ \t]+[ \t]+/u, '')
              const label = members.length > 1 ? members.length + ' 项' : next.waitMs === null ? eventName : next.waitMs + ' ms'
              const style = { '--at': start / range * 100 + '%', '--length': (end - start) / range * 100 + '%' } as CSSProperties
              return <button type="button" key={id + ':' + start} className="timeline-mark"
                data-kind={id} aria-pressed={active} title={members.map((item) => (item.index + 1) + ' ' + item.label).join(' · ')}
                aria-label={'定位动作 ' + (next.index + 1) + ' ' + next.label} style={style}
                onClick={() => { setPreview(null); setCursor(null); select(next.index) }}>
                <span>{label}</span>
              </button>
            })}
          </div>)}
        <span className="timeline-playhead" aria-hidden="true" style={{ left: cursorMs / range * 100 + '%' }} />
      </div>
    </div>
    <p className="timeline-note">刻度为累计显式等待。按键、点击与位移按事件显示，实际运行用时随系统变化。</p>
  </section>
}

export function ActionInspector({ line, index, time, apply, edit }: {
  line: string
  index: number
  time?: MacroTimelineItem
  apply: (line: string) => void
  edit: () => void
}) {
  const [text, setText] = useState(line)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const applyRef = useRef(apply)
  useLayoutEffect(() => { applyRef.current = apply }, [apply])
  const changed = text.trim() !== line.trim()
  const label = time?.lane === 'wait' ? '等待' : time?.lane === 'keyboard' ? '键盘' : time?.lane === 'mouse' ? '鼠标' : '待校验'
  return <aside className="step-inspector" aria-label="动作属性检查器">
    <header><strong>动作属性</strong><span className="font-mono-num">{String(index + 1).padStart(2, '0')}</span></header>
    <dl>
      <div><dt>类型</dt><dd>{label}</dd></div>
      <div><dt>累计等待</dt><dd className="font-mono-num">{time ? format.format(time.elapsedMs) + ' ms' : '—'}</dd></div>
      <div><dt>显式时长</dt><dd className="font-mono-num">{time?.waitMs == null ? '未指定' : time.waitMs + ' ms'}</dd></div>
    </dl>
    <form onSubmit={async (event) => {
      event.preventDefault()
      if (!changed || busy) return
      const form = event.currentTarget
      setBusy(true)
      setError('')
      try {
        const res = await callBackend<{ normalized: string }>('macro/validateStep', { line: text.trim() })
        if (form.isConnected) applyRef.current(res.normalized)
      } catch (cause) {
        if (form.isConnected) setError((cause as Error).message)
      } finally {
        if (form.isConnected) setBusy(false)
      }
    }}>
      <label htmlFor="inspector-action">动作指令</label>
      <ObsidianInput id="inspector-action" value={text} readOnly={busy} onChange={(event) => { setText(event.target.value); setError('') }}
        className="w-full font-mono-num px-2" spellCheck={false} aria-invalid={!!error} />
      {error && <p role="alert">{error}</p>}
      <div className="inspector-actions">
        <Button type="submit" size="xs" disabled={!changed || busy}>应用到草稿</Button>
        <Button type="button" size="xs" variant="ghost" onClick={edit}>详细编辑</Button>
      </div>
    </form>
  </aside>
}
