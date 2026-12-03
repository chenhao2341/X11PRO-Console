import { useEffect, useMemo, useRef, useState } from 'react'
import { useVirtualizer } from '@tanstack/react-virtual'
import { Check, ChevronRight, Keyboard, Link2, MousePointerClick, RotateCcw, Scan, Search } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import type { ProductColor } from '../lib/productImages'
import type { DeviceReadingDto, EngineStateDto, MacroDto, ProfileDto } from '../types/driver'
import { Button, ObsidianInput } from '../components/ui/Controls'
import { StepEditorModal } from '../components/StepAndLegacyModals'
import { X11ProMouseVisual } from '../components/X11ProMouseVisual'
import './bindings.css'

const slots = ['滚轮中键', '后退侧键', '前进侧键']
const getBinding = (profile: ProfileDto | undefined, slot: number) => profile?.shortcuts[slot] || profile?.bindings[slot] || '系统原功能'

export function KeyBindingsPage({ macros, profiles, engine, device, selectedSlot, onSelectSlot, onNotify,
  productColor, onProductColorChange, physicalSlot }: {
  macros: MacroDto[]
  profiles: ProfileDto[]
  engine: EngineStateDto
  device: DeviceReadingDto
  selectedSlot: number
  physicalSlot: { slot: number } | null
  onSelectSlot: (slot: number) => void
  onNotify: (msg: string, isError?: boolean) => void
  productColor: ProductColor
  onProductColorChange: (color: ProductColor) => void
}) {
  const [shortcutOpen, setShortcutOpen] = useState(false)
  const [testText, setTestText] = useState('')
  const [query, setQuery] = useState('')
  const [highlightedSlot, setHighlightedSlot] = useState<number | null>(null)
  const [assigning, setAssigning] = useState(false)
  const pending = useRef(false)
  const listRef = useRef<HTMLDivElement>(null)
  const selectedProfile = profiles.find((profile) => profile.name === engine.selectedProfileName) ?? profiles[0]
  const activeProfile = profiles.find((profile) => profile.name === engine.activeProfileName) ?? selectedProfile
  const currentMacro = selectedProfile?.bindings[selectedSlot] || ''
  const currentShortcut = selectedProfile?.shortcuts[selectedSlot] || ''
  const slotTitle = slots[selectedSlot] ?? slots[1]

  const filtered = useMemo(() => {
    const key = query.trim().toLocaleLowerCase('zh-CN')
    return key ? macros.filter((macro) => (macro.name + ' ' + macro.category).toLocaleLowerCase('zh-CN').includes(key)) : macros
  }, [macros, query])
  const visible = useVirtualizer({ count: filtered.length, getScrollElement: () => listRef.current,
    getItemKey: (index) => filtered[index].name, estimateSize: () => 43, overscan: 5 })

  useEffect(() => {
    const assignedIndex = filtered.findIndex((macro) => macro.name === currentMacro)
    if (!query.trim() && assignedIndex >= 0) visible.scrollToIndex(assignedIndex, { align: 'auto' })
  }, [currentMacro, filtered, selectedSlot, query, visible])

  async function assign(macroName: string, shortcut: string) {
    if (pending.current || !selectedProfile) return
    pending.current = true
    setAssigning(true)
    try {
      await callBackend('binding/assign', { profileName: selectedProfile.name, slot: selectedSlot, macroName, shortcut })
      onNotify(macroName || shortcut ? slotTitle + ' 已绑定「' + (macroName || shortcut) + '」' : slotTitle + ' 已恢复系统原功能')
    } catch (error) { onNotify((error as Error).message, true) }
    finally { pending.current = false; setAssigning(false) }
  }

  async function identifySlot() {
    try { await callBackend(engine.capturing ? 'binding/cancelCapture' : 'binding/startCapture') }
    catch (error) { onNotify((error as Error).message, true) }
  }

  return <div className="binding-workspace">
    <X11ProMouseVisual selectedSlot={selectedSlot} onSelectSlot={onSelectSlot} profile={selectedProfile}
      productColor={productColor} onProductColorChange={onProductColorChange}
      physicalSlot={physicalSlot} highlightedSlot={highlightedSlot} onHighlightSlot={setHighlightedSlot}
      activeStage={device.activeStage} connected={device.connected} capturing={engine.capturing} />
    <aside className="binding-inspector" aria-label="按键分配">
      <header className="binding-header">
        <div><h2>按键分配</h2><p>编辑方案 <strong>{selectedProfile?.name ?? '—'}</strong>
          {activeProfile?.name !== selectedProfile?.name && <span> · 生效 {activeProfile?.name}</span>}</p></div>
        <Button size="xs" variant={engine.capturing ? 'warn' : 'default'} onClick={() => void identifySlot()}>
          <Scan size={14} />{engine.capturing ? '取消识别' : '识别实体键'}
        </Button>
      </header>
      <div className="binding-slot-list" role="group" aria-label="可配置按键">
        {slots.map((name, index) => <button type="button" key={name} aria-pressed={selectedSlot === index}
          aria-label={'选择 ' + name} aria-controls="binding-selected" data-binding-slot={index}
          data-physical={physicalSlot?.slot === index} data-highlighted={highlightedSlot === index}
          onPointerEnter={() => setHighlightedSlot(index)} onPointerLeave={() => setHighlightedSlot(null)}
          onFocus={() => setHighlightedSlot(index)} onBlur={() => setHighlightedSlot(null)} onClick={() => onSelectSlot(index)}>
          <strong>{name}</strong><span title={getBinding(selectedProfile, index)}>{getBinding(selectedProfile, index)}</span>
          <ChevronRight size={13} />
        </button>)}
      </div>
      <section id="binding-selected" className="binding-controls" aria-label="所选按键">
        <div><h3>{slotTitle}</h3><p data-current-binding>{getBinding(selectedProfile, selectedSlot)}</p></div>
        <div>
          <Button size="xs" onClick={() => setShortcutOpen(true)} disabled={assigning || !selectedProfile}><Keyboard size={14} /> 设快捷键</Button>
          <Button size="xs" variant="ghost" onClick={() => void assign('', '')} disabled={assigning || (!currentMacro && !currentShortcut)}>
            <RotateCcw size={14} /> 恢复原功能
          </Button>
        </div>
      </section>
      <section className="binding-macros">
        <div className="binding-macros-heading"><h3><Link2 size={15} /> 绑定到宏 <span>{filtered.length}</span></h3>
          <label className="binding-search"><Search size={13} /><ObsidianInput type="search" aria-label="搜索可绑定的宏" placeholder="搜索宏"
            value={query} onChange={(event) => {
              setQuery(event.target.value)
              if (listRef.current) listRef.current.scrollTop = 0
            }} /></label></div>
        <div ref={listRef} className="binding-macro-scroll">
          {filtered.length === 0 ? <p className="workbench-empty">{query.trim() ? '没有匹配的宏' : '宏库为空'}</p> :
            <div className="relative" style={{ height: visible.getTotalSize() }}>
              {visible.getVirtualItems().map((item) => {
                const macro = filtered[item.index]
                const active = currentMacro === macro.name && !currentShortcut
                return <button type="button" className="binding-macro-item" key={item.key} aria-pressed={active}
                  aria-label={'绑定宏 ' + macro.name} disabled={assigning || !selectedProfile} title={macro.name}
                  style={{ top: item.start, height: item.size - 2 }} onClick={() => void assign(macro.name, '')}>
                  <div><strong>{macro.name}</strong><small>{macro.category ? macro.category + ' · ' : ''}{macro.mode} · {macro.lines.length} 步</small></div>
                  {active && <Check size={15} />}
                </button>
              })}
            </div>}
        </div>
      </section>
      <section className="binding-test">
        <div><h3><MousePointerClick size={15} /> 绑定测试区</h3>
          <span>{!engine.ready ? '映射未就绪' : engine.paused ? '映射已暂停' : '映射已启用'}</span></div>
        <textarea className="binding-test-input" aria-label="绑定测试区" value={testText} rows={2} placeholder="输入并选中文字，然后按实体键"
          onChange={(event) => setTestText(event.target.value)} />
      </section>
    </aside>
    <StepEditorModal open={shortcutOpen} onOpenChange={setShortcutOpen} initialLine={'按键 ' + (currentShortcut || 'Ctrl+C')}
      shortcutOnly onConfirm={(shortcut) => assign('', shortcut)} />
  </div>
}
