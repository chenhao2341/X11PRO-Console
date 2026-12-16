import { useEffect, useMemo, useState } from 'react'
import { ArrowLeft } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { bindingLabels } from '../lib/macroLibrary'
import { summarizeMacro, type ImportBatch, type MacroDto, type MacroPackImportResult,
  type MacroPackPreviewDto, type ProfileDto } from '../types/driver'
import { Button, ModalDialog, ObsidianInput } from './ui/Controls'
import '../packs.css'

type Plan = {
  decisions: Array<null | { name: string | null; match: string | null }>
  added: number; duplicates: number; renamed: number; exceedsCapacity: boolean; revision: number
}

export function MacroComparison({ left, right, profiles, history, incoming }: {
  left: MacroDto; right?: MacroDto; profiles: ProfileDto[]; history: ImportBatch[]; incoming?: boolean
}) {
  return <div className="pack-compare" style={{ gridTemplateColumns: right ? '1fr 1fr' : '1fr' }}>
    {[left, right].map((m, i) => {
      if (!m) return null
      const summary = summarizeMacro(m.lines)
      const date = history.find(b => b.Id === m.batch)?.ImportedAt
      const other = i ? left : right
      return <section key={i}>
        <strong>{m.name}</strong>
        <p>{m.source || m.pack || '本机宏库'}{(m.sourceSlot ?? -1) >= 0 && ' · 槽位 ' + m.sourceSlot}</p>
        {date && <p>{new Date(date).toLocaleString()}{m.edited && ' · 已修改'}</p>}
        <p>{m.mode}{m.mode === '定次循环' && ' × ' + m.repeat} · {summary.count} 步 · {summary.totalDelayMs} ms</p>
        <p>{incoming && m.source && !m.batch ? '文件中的版本 · 不导入绑定' : bindingLabels(m.name, profiles).join('、') || '未绑定'}{m.sideSwitchTakeover && ' · 侧键接管'}</p>
        {m.note && <p>{m.note}</p>}
        <ol>{m.lines.map((line, n) => <li key={n} data-diff={!!other && line !== other.lines[n]}>{line}</li>)}</ol>
      </section>
    })}
  </div>
}

const defaults = (preview: MacroPackPreviewDto) => new Set(preview.rows.filter(r => r.macro && !r.isExtra).map(r => r.rowIndex))

export function MacroPackImportModal({ onOpenChange, preview, onImported, macros, profiles, history }: {
  onOpenChange: (v: boolean) => void; preview: MacroPackPreviewDto
  onImported: (result: MacroPackImportResult & { linked?: boolean }) => void
  macros: MacroDto[]; profiles: ProfileDto[]; history: ImportBatch[]
}) {
  const [scan, setScan] = useState(preview)
  const [name, setName] = useState(preview.packName)
  const [checked, setChecked] = useState(() => defaults(preview))
  const [filter, setFilter] = useState('全部')
  const [detail, setDetail] = useState<number | null>(null)
  const [plan, setPlan] = useState<Plan | null>(null)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')
  const { rows, token } = scan
  const indices = useMemo(() => Array.from(checked), [checked])
  const usable = useMemo(() => rows.filter(r => r.macro), [rows])
  function select(next: Set<number>) {
    setPlan(null)
    setChecked(next)
  }
  useEffect(() => {
    let current = true
    callBackend<Plan>('packs/plan', { token, indices }).then(p => {
      if (current) setPlan(p)
    }).catch(e => { if (current) setMessage(e.message) })
    return () => { current = false }
  }, [token, indices])

  async function commit(linkOnly: boolean) {
    if (!plan || busy) return
    setBusy(true)
    try {
      const res = await callBackend<MacroPackImportResult & { refreshed?: MacroPackPreviewDto; linked?: boolean }>(
        'packs/commit', { token, indices, packName: name, revision: plan.revision, linkOnly })
      if (res.refreshed) {
        setScan(res.refreshed)
        select(defaults(res.refreshed))
        setFilter('全部')
        setMessage('源文件或宏库已变化，已重新计算。请核对勾选项后再确认。')
        return
      }
      onImported(res)
      onOpenChange(false)
    } catch (e) { setMessage((e as Error).message) }
    finally { setBusy(false) }
  }

  const visible = rows.filter(r => {
    const d = plan?.decisions[r.rowIndex]
    if (filter === '只看异常') return !r.macro
    if (filter === '只看新增') return !!d?.name
    if (filter === '同名版本') return d?.name && d.match
    return true
  })
  function candidate(index: number): MacroDto {
    const r = rows[index]
    return { ...r.macro!, name: plan?.decisions[index]?.name || r.name, source: r.file, sourceSlot: r.slot }
  }
  const match = detail === null ? null : plan?.decisions[detail]?.match
  const previous = match ? rows.findIndex(r => checked.has(r.rowIndex) && plan?.decisions[r.rowIndex]?.name === match) : -1
  const compare = macros.find(m => m.name === match) ?? (previous >= 0 ? candidate(previous) : undefined)
  const extras = usable.filter(r => r.isExtra && !checked.has(r.rowIndex)).length
  return <ModalDialog open onOpenChange={v => { if (!busy) onOpenChange(v) }} title={detail === null ? '导入宏包' : '版本详情'}
    maxWidthClass="max-w-3xl" panelClass="pack-dialog">
    {detail !== null ? <>
      <MacroComparison incoming left={compare ?? candidate(detail)} right={compare && candidate(detail)} profiles={profiles} history={history} />
      <Button size="xs" onClick={() => setDetail(null)}><ArrowLeft size={14} /> 返回预览</Button>
    </> : <>
      <label className="pack-actions">导入到 <ObsidianInput aria-label="宏包名称" maxLength={40} value={name}
        disabled={busy || preview.relocating} onChange={e => setName(e.target.value)} />
        <span>保留已有版本，同名新版本自动编号</span></label>
      <div className="pack-totals" aria-live="polite">
        <span>预计新增 <b>{plan?.added ?? '…'}</b> · 同名 {plan?.renamed ?? '…'}</span>
        <span>重复跳过 <b>{plan?.duplicates ?? '…'}</b></span>
        <span>待处理 <b>{rows.length - usable.length}</b></span>
      </div>
      <div className="pack-actions">
        {['全部', '只看新增', '同名版本', '只看异常'].map(f => <button key={f} className="pack-tab" aria-pressed={filter === f} onClick={() => setFilter(f)}>{f}</button>)}
        <Button className="ml-auto" size="xs" disabled={busy} onClick={() => select(new Set(checked.size === usable.length ? [] : usable.map(r => r.rowIndex)))}>
          {checked.size === usable.length ? '取消全选' : '全选可用'}</Button>
      </div>
      <div className="pack-list" key={filter}>
        {visible.map(r => {
          const i = r.rowIndex, d = plan?.decisions[i]
          return <div key={i} className="pack-entry">
            <label><input aria-label={'选择 ' + r.name} type="checkbox" checked={checked.has(i)} disabled={!r.macro || busy}
              onChange={() => { const next = new Set(checked); if (!next.delete(i)) next.add(i); select(next) }} />
              <span>{d?.name || r.name || '无法读取'}{r.isExtra && ' · 扩展槽'}
                <small>{r.file}{r.slot >= 0 && ' · 槽位 ' + r.slot}</small>{r.problem && <small className="pack-warn">{r.problem}</small>}</span>
            </label>
            {r.macro && <button disabled={!d || busy} className="pack-tab" onClick={() => setDetail(i)}>{!d ? '…' : !d.name ? '重复 · 查看' : d.match ? '同名 · 对比' : '新增 · 查看'}</button>}
          </div>
        })}
        {!visible.length && <p>{plan ? '此筛选下没有记录' : '正在计算…'}</p>}
      </div>
      {(message || plan?.exceedsCapacity) && <p role="alert" className="pack-warn">{message || '导入后将超过 1024 条，请减少选择。'}</p>}
      <div className="pack-actions">
        <span>已选 {indices.length} / {usable.length}{extras > 0 && ' · 另有 ' + extras + ' 条扩展槽未选'}</span>
        <Button className="ml-auto" size="sm" disabled={busy} onClick={() => onOpenChange(false)}>取消</Button>
        {preview.relocating && <Button size="sm" disabled={!plan || busy} onClick={() => void commit(true)}>仅更新来源</Button>}
        <Button variant="primary" size="sm" disabled={!plan?.added || !name.trim() || busy || plan.exceedsCapacity} onClick={() => void commit(false)}>
          {busy ? '正在核对…' : !plan ? '计算中…' : !plan.added ? '无新增' : '导入 ' + plan.added + ' 条'}
        </Button>
      </div>
    </>}
  </ModalDialog>
}
