import { useEffect, useState, type ReactNode } from 'react'
import * as Context from '@radix-ui/react-context-menu'
import * as Menu from '@radix-ui/react-dropdown-menu'
import { ChevronRight, Ellipsis, Pin } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { bindingLabels, versionFamily } from '../lib/macroLibrary'
import type { ImportBatch, MacroDto, MacroFolder, MacroPackPreviewDto, ProfileDto } from '../types/driver'
import { Button, ModalDialog, ObsidianInput, RadixSelect } from './ui/Controls'
import { MacroComparison } from './MacroPackImport'

type Command = { action: string; label: string; disabled?: boolean }
type Dialog = { action: string; name: string; revision: number }
type Origins = { name: string; sources: string[] }[]
type Undo = { count: number; revision: number; rows: { name: string; bindings: string[]; edited: boolean }[] }
type Props = {
  macros: MacroDto[]; folders: MacroFolder[]; history: ImportBatch[]; profiles: ProfileDto[]; revision: number
  onPreview: (p: MacroPackPreviewDto) => void
  onNotify: (text: string, error?: boolean) => void
}

const dragType = 'application/x-x11pro-macro'
const titles: Record<string, string> = {
  create: '新建文件夹', rename: '重命名文件夹', remove: '删除文件夹', history: '导入记录与来源',
  version: '版本详情与备注', move: '批量移动', undo: '撤回导入',
}

function ActionList({ commands, onAction, dropdown = false }: {
  commands: Command[]; onAction: (action: string) => void; dropdown?: boolean
}) {
  const Item = dropdown ? Menu.Item : Context.Item
  return commands.map(c => <Item key={c.action} className={'context-item' + (c.action === 'remove' ? ' context-danger' : '')}
    disabled={c.disabled} onSelect={() => onAction(c.action)}>{c.label}</Item>)
}

export function FolderRow({ name, folders, count, expanded, onToggle, run }: {
  name: string; folders: MacroFolder[]; count: number; expanded: boolean; onToggle: () => void; run: Run
}) {
  const [over, setOver] = useState(false)
  const index = folders.findIndex(f => f.name === name)
  const pinned = folders[index]?.pinned
  const commands = [
    { action: 'check', label: '从原目录检查新增' }, { action: 'history', label: '本次导入记录' },
    { action: 'locate', label: '重新定位目录' }, { action: 'export', label: '导出这个包', disabled: count === 0 },
    { action: 'rename', label: '重命名' }, { action: 'pin', label: pinned ? '取消置顶' : '置顶' },
    { action: 'up', label: '上移', disabled: !index || folders[index - 1]?.pinned !== pinned },
    { action: 'down', label: '下移', disabled: folders[index + 1]?.pinned !== pinned },
    { action: 'remove', label: '删除文件夹…' },
  ]
  const onAction = (action: string) => run(action, name)
  return <Context.Root>
    <Context.Trigger asChild>
      <div className="pack-group" data-over={over}
        onDragOver={e => { if (e.dataTransfer.types.includes(dragType)) { e.preventDefault(); setOver(true) } }}
        onDragLeave={() => setOver(false)}
        onDrop={e => {
          setOver(false)
          const macro = e.dataTransfer.getData(dragType)
          if (macro) { e.preventDefault(); run('drop', name, macro) }
        }}>
        <button className="macro-pack-row" data-macro-pack={name} aria-expanded={expanded} onClick={onToggle}>
          <ChevronRight size={14} />{pinned && <Pin size={12} />}<span className="truncate" title={name}>{name}</span>
          <span className="macro-pack-count font-mono-num">{count} 条</span>
        </button>
        <Menu.Root>
          <Menu.Trigger className="pack-more" aria-label={name + ' 菜单'}><Ellipsis size={16} /></Menu.Trigger>
          <Menu.Portal><Menu.Content align="start" className="macro-add-menu appearance-menu pack-menu">
            <ActionList dropdown commands={commands} onAction={onAction} />
          </Menu.Content></Menu.Portal>
        </Menu.Root>
      </div>
    </Context.Trigger>
    <Context.Portal><Context.Content className="macro-add-menu appearance-menu pack-menu">
      <ActionList commands={commands} onAction={onAction} />
    </Context.Content></Context.Portal>
  </Context.Root>
}

export function MemberMenu({ macro, children, run }: { macro: MacroDto; children: ReactNode; run: Run }) {
  return <Context.Root>
    <Context.Trigger asChild>
      <div draggable title="右键对比版本、收藏或移动，拖到文件夹可直接归组" onDragStart={e => { e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData(dragType, macro.name) }}>
        {children}
      </div>
    </Context.Trigger>
    <Context.Portal><Context.Content className="macro-add-menu appearance-menu pack-menu">
      <ActionList commands={[
        { action: 'version', label: '对比版本与备注' }, { action: 'favorite', label: macro.favorite ? '取消收藏' : '收藏' },
        { action: 'move', label: '移动到文件夹…' },
      ]} onAction={action => run(action, macro.name)} />
    </Context.Content></Context.Portal>
  </Context.Root>
}

type Run = (action: string, name?: string, value?: string) => void

export function usePackManager(props: Props) {
  const { revision, macros, onNotify, onPreview } = props
  const [dialog, setDialog] = useState<Dialog | null>(null)

  async function run(action: string, name = '', value = '') {
    try {
      if (action === 'check' || action === 'locate') {
        const preview = action === 'check'
          ? await callBackend<MacroPackPreviewDto>('packs/check', { name })
          : await callBackend<MacroPackPreviewDto | null>('legacy/pickAndParseG502', { folder: true, target: name })
        if (preview) onPreview({ ...preview, relocating: action === 'locate' })
      } else if (action === 'export') {
        const path = await callBackend<string | null>('packs/export', { name })
        if (path) onNotify('已导出到 ' + path)
      } else if (titles[action]) {
        setDialog({ action, name, revision })
      } else {
        const favorite = action === 'favorite'
        const params = action === 'drop' ? { action: 'move', value: name, names: [value] }
          : favorite ? { action, names: [name], value: macros.find(m => m.name === name)?.favorite ? 'no' : 'yes' }
          : { action, name }
        await callBackend('packs/organize', { ...params, revision })
        if (action === 'drop') onNotify('已移到「' + name + '」')
      }
    } catch (e) { onNotify((e as Error).message, true) }
  }

  return { run, dialog: dialog && <PackDialog {...props} dialog={dialog} close={() => setDialog(null)} /> }
}

function PackDialog({ dialog, close, macros, profiles, history, folders, onNotify }: Props & { dialog: Dialog; close: () => void }) {
  const { action, name, revision } = dialog
  const macro = macros.find(m => m.name === name)
  const members = macros.filter(m => m.pack === name)
  const bound = members.filter(m => bindingLabels(m.name, profiles).length)
  const versions = macros.filter(m => m !== macro && versionFamily(m.name) === versionFamily(name))
  const [other, setOther] = useState(versions[0]?.name)
  const [value, setValue] = useState(action === 'rename' ? name : action === 'version' ? macro?.note || '' : '')
  const [checked, setChecked] = useState(new Set(name ? [name] : []))
  const [search, setSearch] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [origins, setOrigins] = useState<Origins | null>(null)
  const [undo, setUndo] = useState<(Undo & { id: string }) | null>(null)
  const filtered = macros.filter(m => (m.name + ' ' + (m.pack || '')).toLowerCase().includes(search.toLowerCase()))
  const location = folders.find(f => f.name === name)?.location
  const legacy = members.some(m => !m.batch)

  useEffect(() => {
    if (action !== 'history' || !legacy) return
    let active = true
    callBackend<Origins>('packs/origins', { name }).then(result => { if (active) setOrigins(result) })
      .catch(e => { if (active) { setError(e.message); setOrigins([]) } })
    return () => { active = false }
  }, [action, name, legacy])

  async function submit(op: string, id?: string) {
    setBusy(true)
    setError('')
    try {
      if (op === 'undo') {
        const result = await callBackend<Undo>('packs/undo', { id, confirm: !!undo, revision: undo?.revision ?? revision })
        if (!undo) { setUndo({ ...result, id: id! }); return }
        onNotify('已撤回 ' + result.count + ' 条，源文件已保留')
      } else {
        await callBackend('packs/organize', { action: op, name, value, revision, names: op === 'move' ? [...checked] : op === 'note' ? [name] : [] })
        onNotify(op === 'move' ? '已整理 ' + checked.size + ' 条宏' : '宏库已更新')
      }
      close()
    } catch (e) { setError((e as Error).message) }
    finally { setBusy(false) }
  }

  return <ModalDialog open onOpenChange={v => { if (!v && !busy) close() }} title={titles[undo ? 'undo' : action]}
    panelClass="pack-dialog" maxWidthClass={action === 'version' ? 'max-w-3xl' : 'max-w-xl'}>
    {action === 'create' || action === 'rename' ? <>
      <ObsidianInput aria-label="文件夹名称" autoFocus placeholder="文件夹名称" value={value} maxLength={40}
        onChange={e => setValue(e.target.value)} onKeyDown={e => {
          if (e.key === 'Enter' && !e.nativeEvent.isComposing && value.trim() && !busy) void submit(action)
        }} />
      <p>只整理宏库中的分组，磁盘上的文件保持原位。</p>
    </> : action === 'remove' ? <>
      <p>「{name}」有 {members.length} 条宏。删除文件夹后，保留的宏将移到未分组，原文件仍在。</p>
      <p>{bound.length} 条宏被方案引用，始终保留。选择同时删除时，将移除其余 {members.length - bound.length} 条。</p>
      <label className="pack-actions"><input type="checkbox" checked={value === 'remove'} onChange={e => setValue(e.target.checked ? 'remove' : '')} />
        同时删除未绑定的宏（包括已编辑和收藏的宏）</label>
    </> : action === 'move' ? <>
      <RadixSelect value={'dest:' + value} onValueChange={v => setValue(v.slice(5))} options={[{ value: 'dest:', label: '移到未分组' },
        ...folders.map(f => ({ value: 'dest:' + f.name, label: '移到 ' + f.name }))]} />
      <div className="pack-actions"><ObsidianInput className="flex-1" placeholder="搜索宏或文件夹" value={search} onChange={e => setSearch(e.target.value)} />
        <Button size="xs" onClick={() => setChecked(new Set([...checked, ...filtered.map(m => m.name)]))}>选中搜索结果</Button>
        <Button size="xs" onClick={() => setChecked(new Set())}>清空</Button></div>
      <div className="pack-list">{filtered.map(m => <label key={m.name} className="pack-entry">
        <input type="checkbox" checked={checked.has(m.name)} onChange={() => {
          const next = new Set(checked)
          if (!next.delete(m.name)) next.add(m.name)
          setChecked(next)
        }} />{m.name}<small className="ml-auto">{m.pack || '未分组'}</small>
      </label>)}</div>
    </> : action === 'version' && macro ? <>
      {!!versions.length && <RadixSelect value={other} onValueChange={setOther}
        options={versions.map(m => ({ value: m.name, label: '对比 · ' + m.name }))} />}
      <MacroComparison left={macro} right={versions.find(m => m.name === other)} profiles={profiles} history={history} />
      <ObsidianInput placeholder={'为「' + name + '」添加版本备注'} aria-label="版本备注" value={value} maxLength={160} onChange={e => setValue(e.target.value)} />
    </> : action === 'history' && !undo ? <>
      <p className="break-all">{name} · {location || '尚未关联来源'}</p>
      <div className="pack-list">
        {history.filter(b => b.Pack === name).map(b => <div key={b.Id} className="pack-entry">
          <span>{new Date(b.ImportedAt).toLocaleString()}<small>新增 {b.Added} 条 · 已撤回 {b.Reverted} 条</small></span>
          <Button size="xs" className="ml-auto" disabled={busy} onClick={() => void submit('undo', b.Id)}>预览撤回</Button>
        </div>)}
        {legacy && <p>历史宏按内容匹配原文件，缺少批次记录的宏会保留。</p>}
        {!members.length && !history.some(b => b.Pack === name) && <p>还没有导入记录</p>}
        {members.slice().reverse().map(m => {
          const sources = origins?.find(o => o.name === m.name)?.sources
          const batch = history.find(b => b.Id === m.batch)
          return <div key={m.name} className="pack-entry"><span>{m.name}{m.edited && ' · 已修改'}
            <small>{batch ? new Date(batch.ImportedAt).toLocaleString() + ' · ' + m.source + ((m.sourceSlot ?? -1) >= 0 ? ' · 槽位 ' + m.sourceSlot : '')
              : !origins ? '正在匹配…' : !sources?.length ? '来源待确认' : (sources.length > 1 ? '候选来源 · ' : '内容匹配 · ') + sources.join('、')}</small>
          </span></div>
        })}
      </div>
    </> : undo ? <>
      <p>可撤回 {undo.count} 条。已编辑、移动、收藏或被方案引用的宏会保留。原文件不受影响。</p>
      <div className="pack-list">{undo.rows.map(r => <div className="pack-entry" key={r.name}>
        {r.name}<small className="ml-auto">{[r.edited ? '已修改' : '', ...r.bindings].filter(Boolean).join('、') || '可撤回'}</small>
      </div>)}</div>
    </> : null}
    {error && <p className="pack-warn" role="alert">{error}</p>}
    <div className="pack-actions justify-end">
      <Button size="sm" disabled={busy} onClick={() => undo ? setUndo(null) : close()}>{undo ? '返回' : action === 'history' ? '关闭' : '取消'}</Button>
      {undo ? <Button size="sm" variant="danger" disabled={!undo.count || busy} onClick={() => void submit('undo', undo.id)}>确认撤回 {undo.count} 条</Button>
        : action !== 'history' && <Button size="sm" disabled={busy || (action === 'move' ? !checked.size : ['create', 'rename'].includes(action) && !value.trim())}
          variant={action === 'remove' ? 'danger' : 'primary'}
          onClick={() => void submit(action === 'version' ? 'note' : action === 'remove' && !value ? 'ungroup' : action)}>
          {action === 'move' ? '移动 ' + checked.size + ' 条' : action === 'version' ? '保存备注' : action === 'remove' ?
            value ? '删除文件夹和 ' + (members.length - bound.length) + ' 条宏' : '只删除文件夹' : '确定'}
        </Button>}
    </div>
  </ModalDialog>
}
