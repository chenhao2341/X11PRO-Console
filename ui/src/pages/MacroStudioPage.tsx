import React, { memo, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import * as Collapsible from '@radix-ui/react-collapsible'
import * as ContextMenu from '@radix-ui/react-context-menu'
import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import { useVirtualizer } from '@tanstack/react-virtual'
import { Group, Panel, Separator } from 'react-resizable-panels'
import {
  DndContext,
  KeyboardSensor,
  PointerSensor,
  closestCenter,
  useSensor,
  useSensors,
  type DragEndEvent,
} from '@dnd-kit/core'
import {
  SortableContext,
  arrayMove,
  sortableKeyboardCoordinates,
  useSortable,
  verticalListSortingStrategy,
} from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import {
  ArrowDown,
  ArrowUp,
  ChartNoAxesGantt,
  ChevronLeft,
  ChevronRight,
  ChevronDown,
  Clock3,
  Code2,
  Copy,
  FileInput,
  FolderPlus,
  FolderInput,
  Star,
  FolderOpen,
  GripVertical,
  Keyboard,
  Link2,
  ListChecks,
  Lock,
  Mouse,
  Move,
  PanelRight,
  Pencil,
  Play,
  Plus,
  Radio,
  RotateCcw,
  Save,
  Search,
  Square,
  Trash2,
  X,
} from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { macroLibraryRows } from '../lib/macroLibrary'
import {
  parseStepDisplay,
  projectMacroTimeline,
  summarizeMacro,
  type EngineStateDto,
  type MacroPackPreviewDto,
  type MacroDto,
  type ProfileDto,
  type MacroFolder,
  type ImportBatch,
} from '../types/driver'
import { Button, ModalDialog, ObsidianInput, RadixSelect } from '../components/ui/Controls'
import { SegmentedControl } from '../components/ui/SegmentedControl'
import { StepEditorModal } from '../components/StepAndLegacyModals'
import { MacroPackImportModal } from '../components/MacroPackImport'
import { FolderRow, MemberMenu, usePackManager } from '../components/PackManager'
import { ActionInspector, MacroTimeline } from '../components/MacroTimeline'

const BUTTON_SLOTS = [
  { value: '0', label: '滚轮中键 (Slot 3)' },
  { value: '1', label: '后退侧键 (Slot 4)' },
  { value: '2', label: '前进侧键 (Slot 5)' },
]

const MACRO_VIEWS = [
  { value: 'quick', label: '快速编辑', icon: ListChecks },
  { value: 'timeline', label: '高级时间轴', icon: ChartNoAxesGantt },
] as const

const INSERT_ACTIONS = [
  { kind: '按键', label: '按键', icon: Keyboard },
  { kind: '点击', label: '鼠标', icon: Mouse },
  { kind: '等待', label: '等待', icon: Clock3 },
  { kind: '移动', label: '位移', icon: Move },
] as const

const MODE_OPTIONS: Array<{ id: string; title: string; desc: string }> = [
  { id: '单次', title: '单次执行', desc: '按一下执行 1 轮' },
  { id: '定次循环', title: '定次循环', desc: '执行指定次数后停' },
  { id: '按住执行', title: '按住执行', desc: '松开物理按键即停' },
  { id: '再次按下停止', title: '再次按下停止', desc: '按一次连发再按停止' },
]

type StepItem = { uid: string; line: string }

const MacroLibraryRow = memo(function MacroLibraryRow({
  macro,
  active,
  boundLabels,
  onClick,
}: {
  macro: MacroDto
  active: boolean
  boundLabels?: string[]
  onClick: () => void
}) {
  const sum = useMemo(() => summarizeMacro(macro.lines || []), [macro.lines])
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={active}
      className="macro-library-row relative w-full text-left cursor-pointer"
    >
      <div className="flex items-center justify-between gap-1.5">
        <span
          className="truncate font-semibold text-[14px] text-[var(--ink-1)]"
          title={macro.note ? macro.name + ' · ' + macro.note : macro.name}
        >
          {macro.favorite && <Star size={12} className="inline mr-1 text-[var(--warn)]" fill="currentColor" />}{macro.name}
        </span>
        <div className="flex items-center gap-1 shrink-0">
          {boundLabels && boundLabels.length > 0 && (
            <span className="macro-binding-tag truncate" title={boundLabels.join(' / ')}>
              {boundLabels.join('/')}
            </span>
          )}
        </div>
      </div>
      <div className="macro-library-meta">
        <span className="truncate" title={macro.category || undefined}>{macro.mode}</span>
        <span className="font-mono-num shrink-0">{sum.count} 步{sum.totalDelayMs > 0 && ` · ${sum.totalDelayMs} ms`}</span>
      </div>
    </button>
  )
})

const SortableStepRow = memo(function SortableStepRow({
  item,
  index,
  selected,
  onSelect,
  onNavigate,
  onEdit,
  onDelete,
  onMove,
  canMoveDown,
  onDuplicate,
  onUpdateDelay,
}: {
  item: StepItem
  index: number
  selected: boolean
  onSelect: () => void
  onNavigate: (key: 'ArrowUp' | 'ArrowDown' | 'Home' | 'End') => void
  onEdit: () => void
  onDelete: () => void
  onMove: (delta: -1 | 1) => void
  canMoveDown: boolean
  onDuplicate: () => void
  onUpdateDelay: (newMs: number) => void
}) {
  const { attributes, listeners, setNodeRef, setActivatorNodeRef, transform, transition, isDragging } = useSortable({ id: item.uid })
  const style: React.CSSProperties = {
    transform: CSS.Transform.toString(transform),
    transition,
    opacity: isDragging ? 0.65 : 1,
    contentVisibility: 'auto',
    containIntrinsicSize: 'auto var(--macro-row-height)',
  }
  const parsed = parseStepDisplay(item.line)
  const [editingMs, setEditingMs] = useState(false)
  const [msInput, setMsInput] = useState(String(parsed.delayMs || 50))

  useEffect(() => {
    setMsInput(String(parsed.delayMs || 50))
  }, [parsed.delayMs])

  const isWait = parsed.kind === '等待'
  const isUnknown = parsed.kind === '未知'

  const commitMs = () => {
    setEditingMs(false)
    const val = Math.round(Number(msInput))
    if (Number.isFinite(val) && val >= 1 && val <= 65535 && val !== parsed.delayMs) {
      onUpdateDelay(val)
    } else {
      setMsInput(String(parsed.delayMs || 50))
    }
  }

  return (
    <ContextMenu.Root>
      <ContextMenu.Trigger asChild>
    <div
      ref={setNodeRef}
      style={style}
      data-action-row="true"
      data-action-selected={selected || undefined}
      data-dragging={isDragging || undefined}
      onContextMenu={onSelect}
      onClick={onSelect}
      onDoubleClick={() => {
        if (isWait) setEditingMs(true)
        else onEdit()
      }}
      className="macro-action-row group relative grid min-w-0 items-center cursor-pointer"
    >
      <span className="font-mono-num text-[12px] text-[var(--ink-3)] z-10">{String(index + 1).padStart(2, '0')}</span>

      <button
        type="button"
        ref={setActivatorNodeRef}
        {...attributes}
        {...listeners}
        onClick={(e) => e.stopPropagation()}
        className="text-[var(--ink-3)] hover:text-[var(--ink-1)] cursor-grab active:cursor-grabbing z-10"
        title="拖动调整顺序，或按空格拾取后用方向键移动"
        aria-label={'调整动作 ' + (index + 1) + ' 的顺序'}
      >
        <GripVertical className="w-4 h-4" />
      </button>

      <button type="button" aria-label={'选择动作 ' + (index + 1) + ' ' + item.line} aria-pressed={selected}
        data-action-picker aria-keyshortcuts="ArrowUp ArrowDown Home End"
        onKeyDown={(event) => {
          if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return
          const { key } = event
          if (key === 'ArrowUp' || key === 'ArrowDown' || key === 'Home' || key === 'End') {
            event.preventDefault()
            onNavigate(key)
          }
        }}
        onClick={(event) => { event.stopPropagation(); onSelect() }}
        className={`z-10 w-full truncate text-left ${isUnknown ? 'text-[var(--danger)]' : 'text-[var(--ink-2)]'}`}>{parsed.kind}</button>

      <div className="z-10 flex items-center gap-2 min-w-0">
        {isWait && editingMs ? (
          <input
            type="number"
            min={1}
            max={65535}
            autoFocus
            value={msInput}
            onClick={(e) => e.stopPropagation()}
            onChange={(e) => setMsInput(e.target.value)}
            onBlur={commitMs}
            onKeyDown={(e) => {
              if (e.key === 'Enter') commitMs()
              if (e.key === 'Escape') {
                setEditingMs(false)
                setMsInput(String(parsed.delayMs))
              }
            }}
            className="w-24 h-7 px-2 rounded bg-[var(--bg-input)] border border-[var(--accent)] font-mono-num text-[12.5px] text-[var(--ink-1)] focus:outline-none"
          />
        ) : (
          <span
            onClick={(e) => {
              if (isWait) {
                e.stopPropagation()
                setEditingMs(true)
              }
            }}
            className={`truncate font-medium font-mono-num text-[var(--ink-1)] ${isWait ? 'macro-wait-value' : ''}`}
            title={isWait ? '单击快速修改延迟毫秒数' : undefined}
          >
            {parsed.value}
          </span>
        )}
      </div>

      <div className="macro-row-actions z-10 flex items-center gap-0.5 transition-opacity">
        <button
          type="button"
          onClick={(e) => {
            e.stopPropagation()
            onEdit()
          }}
          className="p-1.5 rounded-md hover:bg-[var(--bg-hover)] text-[var(--ink-2)] hover:text-[var(--ink-1)] cursor-pointer"
          title="编辑此步"
          aria-label={'编辑动作 ' + (index + 1)}
        >
          <Pencil className="w-3.5 h-3.5" />
        </button>
        <button
          type="button"
          onClick={(e) => {
            e.stopPropagation()
            onDelete()
          }}
          className="p-1.5 rounded-md hover:bg-[var(--danger)]/20 text-[var(--ink-2)] hover:text-[var(--danger)] cursor-pointer"
          title="删除此步"
          aria-label={'删除动作 ' + (index + 1)}
        >
          <Trash2 className="w-3.5 h-3.5" />
        </button>
      </div>
    </div>
      </ContextMenu.Trigger>
      <ContextMenu.Portal>
        <ContextMenu.Content className="context-panel">
          <ContextMenu.Item className="context-item" onSelect={onEdit}>编辑动作</ContextMenu.Item>
          <ContextMenu.Item className="context-item" disabled={index === 0} onSelect={() => onMove(-1)}>上移动作</ContextMenu.Item>
          <ContextMenu.Item className="context-item" disabled={!canMoveDown} onSelect={() => onMove(1)}>下移动作</ContextMenu.Item>
          <ContextMenu.Item className="context-item" onSelect={onDuplicate}>复制动作</ContextMenu.Item>
          <ContextMenu.Separator className="context-separator" />
          <ContextMenu.Item className="context-item context-danger" onSelect={onDelete}>删除动作</ContextMenu.Item>
        </ContextMenu.Content>
      </ContextMenu.Portal>
    </ContextMenu.Root>
  )
})

export function MacroStudioPage({
  macros,
  folders,
  history,
  revision,
  profiles,
  engine,
  selectedMacroName,
  onSelectMacroName,
  selectedSlot,
  onSelectSlot,
  onNotify,
  onDirtyChange,
  macroRequest,
}: {
  macros: MacroDto[]
  folders: MacroFolder[]
  history: ImportBatch[]
  revision: number
  profiles: ProfileDto[]
  engine: EngineStateDto
  selectedMacroName: string | null
  onSelectMacroName: (name: string | null) => void
  selectedSlot: number
  onSelectSlot: (slot: number) => void
  onNotify: (msg: string, isError?: boolean) => void
  onDirtyChange: (dirty: boolean) => void
  macroRequest?: { name: string; token: number } | null
}) {
  const [search, setSearch] = useState('')
  const [catFilter, setCatFilter] = useState('__all__')
  const [expandedPacks, setExpandedPacks] = useState<Set<string>>(new Set())
  const [loadedOriginalName, setLoadedOriginalName] = useState<string | null>(null)
  const [name, setName] = useState('')
  const [category, setCategory] = useState('')
  const [mode, setMode] = useState('单次')
  const [repeat, setRepeat] = useState(1)
  const [sideSwitchTakeover, setSideSwitchTakeover] = useState(false)
  const [switchDelayMs, setSwitchDelayMs] = useState(150)
  const [steps, setSteps] = useState<StepItem[]>([])
  const [rawMode, setRawMode] = useState(false)
  const [editorView, setEditorView] = useState<'quick' | 'timeline'>('quick')
  const [inspectorVisible, setInspectorVisible] = useState(true)
  const [saving, setSaving] = useState(false)
  const savingRef = useRef(false)
  const openingNewMacro = useRef(false)
  const editRevision = useRef(0)
  const handledRequest = useRef<number | undefined>(undefined)
  const libraryRef = useRef<HTMLDivElement>(null)
  const actionListRef = useRef<HTMLDivElement>(null)
  const actionSearchButton = useRef<HTMLButtonElement>(null)
  const [actionSearchOpen, setActionSearchOpen] = useState(false)
  const [actionQuery, setActionQuery] = useState('')
  const [rawText, setRawText] = useState('')
  const [dirty, setDirtyState] = useState(false)
  const setDirty = (value: boolean) => {
    if (value) editRevision.current++
    setDirtyState(value)
    onDirtyChange(value)
  }
  const [selectedStepIdx, setSelectedStepIdx] = useState<number>(-1)
  const [insertAnchor, setInsertAnchor] = useState<'before' | 'after' | 'end'>('after')
  const [testPadText, setTestPadText] = useState('')
  const [testPadOpen, setTestPadOpen] = useState(false)
  const [runOpen, setRunOpen] = useState(false)

  const [stepModalOpen, setStepModalOpen] = useState(false)
  const [stepModalInit, setStepModalInit] = useState('按键 A')
  const [stepEditIdx, setStepEditIdx] = useState<number | null>(null)

  const [confirmDiscardOpen, setConfirmDiscardOpen] = useState(false)
  const [pendingAction, setPendingAction] = useState<(() => void) | null>(null)
  const [confirmDeleteOpen, setConfirmDeleteOpen] = useState(false)

  const [packPreview, setPackPreview] = useState<MacroPackPreviewDto | null>(null)

  const testPadRef = useRef<HTMLTextAreaElement>(null)
  const uidCounter = useRef(1)
  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 4 } }),
    useSensor(KeyboardSensor, { coordinateGetter: sortableKeyboardCoordinates }))

  const makeItems = useCallback(
    (lines: string[]): StepItem[] => lines.map((line) => ({ uid: `s_${uidCounter.current++}`, line })),
    [],
  )

  const loadMacroIntoEditor = (macro: MacroDto | null, isNewCopy = false, preserveSelection = false) => {
    if (!macro) {
      setLoadedOriginalName(null)
      setName('')
      setCategory('')
      setMode('单次')
      setRepeat(1)
      setSideSwitchTakeover(false)
      setSwitchDelayMs(150)
      setSteps([])
      setRawText('')
      setSelectedStepIdx(-1)
      setDirty(false)
      return
    }
    openingNewMacro.current = isNewCopy
    setLoadedOriginalName(isNewCopy ? null : macro.name)
    setName(macro.name)
    setCategory(macro.category || '')
    setMode(macro.mode || '单次')
    setRepeat(macro.repeat || 1)
    setSideSwitchTakeover(Boolean(macro.sideSwitchTakeover))
    setSwitchDelayMs(macro.switchDelayMs ?? 150)
    setSteps(makeItems(macro.lines || []))
    setRawText((macro.lines || []).join('\n'))
    const lineCount = macro.lines.length
    setSelectedStepIdx((index) => lineCount === 0 ? -1 : preserveSelection ? Math.min(Math.max(0, index), lineCount - 1) : 0)
    setDirty(isNewCopy)
  }

  useEffect(() => {
    if (dirty || openingNewMacro.current) return
    const target =
      (selectedMacroName ? macros.find((m) => m.name === selectedMacroName) : undefined) ??
      macros.find((macro) => !macro.pack) ??
      null
    if (target) {
      const sameMacro = loadedOriginalName === target.name
      if (!sameMacro) onSelectMacroName(target.name)
      const unchanged = sameMacro && name === target.name && category === (target.category || '') && mode === target.mode &&
        repeat === target.repeat && sideSwitchTakeover === Boolean(target.sideSwitchTakeover) && switchDelayMs === (target.switchDelayMs ?? 150) &&
        activeLines.length === target.lines.length && activeLines.every((line, index) => line === target.lines[index])
      if (!unchanged) loadMacroIntoEditor(target, false, sameMacro)
    } else if (loadedOriginalName !== null) {
      loadMacroIntoEditor(null, false)
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [macros, selectedMacroName])

  useEffect(() => {
    const syncStepsListener = (ev: CustomEvent<{ lines: string[] }>) => {
      if (!ev.detail?.lines?.length) return
      appendLinesToEditor(ev.detail.lines)
    }
    window.addEventListener('x11-recorded-steps', syncStepsListener as EventListener)
    return () => window.removeEventListener('x11-recorded-steps', syncStepsListener as EventListener)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [rawMode, steps])

  const categories = useMemo(() => {
    const set = new Set<string>()
    macros.forEach((m) => {
      if (m.category) set.add(m.category)
    })
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'zh-CN'))
  }, [macros])

  const [view, setLibraryView] = useState('全部')
  const [recent, setRecent] = useState<string[]>(() => {
    try {
      const items = JSON.parse(localStorage.getItem('x11pro.macro.recent') || '[]')
      return Array.isArray(items) ? items.filter(item => typeof item === 'string').slice(0, 20) : []
    } catch { return [] }
  })
  function remember(item: string) {
    const next = [item, ...recent.filter(n => n !== item)].slice(0, 20)
    setRecent(next)
    try { localStorage.setItem('x11pro.macro.recent', JSON.stringify(next)) } catch { /* session only */ }
  }
  const manager = usePackManager({ macros, profiles, folders, history, revision, onPreview: setPackPreview, onNotify })
  const libraryRows = useMemo(() => {
    const subset = view === '收藏' ? macros.filter(m => m.favorite)
      : view === '最近' ? recent.flatMap(n => macros.filter(m => m.name === n)) : macros
    return macroLibraryRows(subset, search, catFilter, expandedPacks, folders, view !== '全部')
  }, [macros, search, catFilter, expandedPacks, folders, view, recent])
  const matchCount = libraryRows.reduce((total, item) => total + (item.type === 'pack' ? item.expanded ? 0 : item.count : 1), 0)
  useEffect(() => { libraryRef.current?.scrollTo({ top: 0 }) }, [search, catFilter, view])


  const library = useVirtualizer({ count: libraryRows.length, getScrollElement: () => libraryRef.current,
    getItemKey: (index) => libraryRows[index].key, estimateSize: (index) => libraryRows[index].type === 'pack' ? 38 : 60, overscan: 6 })
  useEffect(() => {
    const index = libraryRows.findIndex((item) => item.type === 'macro' && item.macro.name === selectedMacroName)
    if (index >= 0) library.scrollToIndex(index, { align: 'auto' })
    // Keep the scroll in place after expanding a pack so its header and new rows stay in view.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [library, selectedMacroName])

  const selectedProfile = useMemo(
    () => profiles.find((p) => p.name === engine.selectedProfileName) ?? profiles[0],
    [profiles, engine.selectedProfileName],
  )
  const activeProfile = useMemo(
    () => profiles.find((p) => p.name === engine.activeProfileName) ?? selectedProfile,
    [profiles, engine.activeProfileName, selectedProfile],
  )

  const boundSlotsMap = useMemo(() => {
    const map = new Map<string, string[]>()
    if (!selectedProfile) return map
    const labels = ['中键', '侧后', '侧前']
    selectedProfile.bindings.forEach((b, i) => {
      if (!b) return
      const arr = map.get(b) ?? []
      arr.push(labels[i])
      map.set(b, arr)
    })
    return map
  }, [selectedProfile])

  const activeLines = useMemo(
    () => (rawMode ? rawText.split(/\r?\n/).filter((l) => l.trim().length > 0) : steps.map((s) => s.line)),
    [rawMode, rawText, steps],
  )
  const summary = useMemo(() => summarizeMacro(activeLines), [activeLines])
  const actionMatches = useMemo(() => {
    const keyword = actionQuery.trim().toLocaleLowerCase('zh-CN')
    if (!actionSearchOpen || rawMode || !keyword) return []
    return activeLines.flatMap((line, index) =>
      line.toLocaleLowerCase('zh-CN').includes(keyword) ? [index] : [])
  }, [actionQuery, activeLines, actionSearchOpen, rawMode])
  const actionMatchIndex = actionMatches.indexOf(selectedStepIdx)
  const timing = useMemo(() => editorView === 'timeline' && !rawMode ? projectMacroTimeline(activeLines) : null,
    [activeLines, editorView, rawMode])

  const guardDiscard = (fn: () => void) => {
    if (savingRef.current) { onNotify('宏正在保存，请稍候'); return }
    if (!dirty) {
      fn()
      return
    }
    setPendingAction(() => fn)
    setConfirmDiscardOpen(true)
  }

  useEffect(() => {
    if (!macroRequest || handledRequest.current === macroRequest.token) return
    handledRequest.current = macroRequest.token
    const target = macros.find((item) => item.name === macroRequest.name)
    if (!target) return
    if (target.name === loadedOriginalName) {
      if (target.pack) setExpandedPacks(prev => new Set(prev).add(target.pack!))
      return
    }
    guardDiscard(() => {
      if (target.pack) setExpandedPacks(prev => new Set(prev).add(target.pack!))
      onSelectMacroName(target.name)
      loadMacroIntoEditor(target)
    })
    // Commands are processed once per request, including while a snapshot arrives.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [macroRequest])

  const setView = (next: 'quick' | 'timeline') => {
    if (rawMode) {
      setSteps(makeItems(activeLines))
      setRawMode(false)
    }
    setEditorView(next)
  }

  const selectTimelineStep = (index: number) => {
    setSelectedStepIdx(index)
    const list = actionListRef.current
    const viewport = list?.closest<HTMLElement>('.macro-actions-scroll')
    const row = list?.children.item(index)
    if (!viewport || !row) return
    const bounds = viewport.getBoundingClientRect()
    const action = row.getBoundingClientRect()
    const headerHeight = viewport.querySelector('.macro-action-head')?.getBoundingClientRect().height ?? 0
    if (action.top < bounds.top + headerHeight) viewport.scrollTop += action.top - bounds.top - headerHeight
    else if (action.bottom > bounds.bottom) viewport.scrollTop += action.bottom - bounds.bottom
  }

  const updateLines = (nextLines: string[], newSelectedIdx?: number) => {
    setSteps(makeItems(nextLines))
    setRawText(nextLines.join('\n'))
    setDirty(true)
    if (typeof newSelectedIdx === 'number') setSelectedStepIdx(newSelectedIdx)
  }

  function jumpToActionMatch(direction: -1 | 1) {
    if (!actionMatches.length) return
    const start = actionMatchIndex < 0 && direction === -1 ? 0 : actionMatchIndex
    selectTimelineStep(actionMatches[(start + direction + actionMatches.length) % actionMatches.length])
  }

  function navigateAction(index: number, key: 'ArrowUp' | 'ArrowDown' | 'Home' | 'End') {
    const target = key === 'Home' ? 0 : key === 'End' ? steps.length - 1 : index + (key === 'ArrowUp' ? -1 : 1)
    if (target < 0 || target >= steps.length) return
    selectTimelineStep(target)
    actionListRef.current?.children.item(target)?.querySelector<HTMLElement>('[data-action-picker]')?.focus({ preventScroll: true })
  }

  function closeActionSearch() {
    setActionSearchOpen(false)
    setActionQuery('')
    actionSearchButton.current?.focus()
  }

  const appendLinesToEditor = (newLines: string[]) => {
    if (newLines.length === 0) return
    setSteps((prev) => {
      const merged = [...prev, ...makeItems(newLines)]
      setRawText(merged.map((s) => s.line).join('\n'))
      setSelectedStepIdx(merged.length - 1)
      return merged
    })
    setDirty(true)
  }

  const toggleRawMode = () => {
    if (rawMode) {
      const parsedLines = rawText.split(/\r?\n/).filter((l) => l.trim().length > 0)
      setSteps(makeItems(parsedLines))
      setRawMode(false)
    } else {
      setRawText(steps.map((s) => s.line).join('\n'))
      setRawMode(true)
    }
  }

  const buildDraftDto = (): MacroDto => ({
    name: name.trim(),
    category: category.trim(),
    mode,
    repeat: Number.isFinite(repeat) ? repeat : 1,
    sideSwitchTakeover: mode === '按住执行' && sideSwitchTakeover,
    switchDelayMs,
    lines: activeLines,
  })

  const saveMacro = async () => {
    if (savingRef.current || engine.recording) return
    savingRef.current = true
    setSaving(true)
    const revision = editRevision.current
    try {
      const saved = await callBackend<MacroDto>('macro/save', {
        macro: buildDraftDto(),
        previousName: loadedOriginalName ?? '',
      })
      openingNewMacro.current = false
      if (revision === editRevision.current) setDirty(false)
      setLoadedOriginalName(saved.name)
      onSelectMacroName(saved.name)
      onNotify(revision === editRevision.current ? `已保存宏「${saved.name}」` : '已保存提交时的版本，后续改动仍在草稿中')
    } catch (err) {
      onNotify((err as Error).message, true)
    } finally {
      savingRef.current = false
      setSaving(false)
    }
  }

  useEffect(() => {
    const handleSave = (event: KeyboardEvent) => {
      if (engine.recording || event.defaultPrevented || !(event.ctrlKey || event.metaKey) || event.altKey || event.repeat || event.key.toLowerCase() !== 's') return
      if (document.querySelector('[role="dialog"][data-state="open"]')) return
      event.preventDefault()
      void saveMacro()
    }
    window.addEventListener('keydown', handleSave)
    return () => window.removeEventListener('keydown', handleSave)
  })

  const copyCurrentMacro = () => {
    if (savingRef.current) return
    const base = name.trim() || '新宏'
    const existing = new Set(macros.map((m) => m.name.toLowerCase()))
    let copyName = base
    for (let i = 1; ; i++) {
      const suffix = i === 1 ? '（副本）' : `（副本 ${i}）`
      copyName = base.slice(0, Math.max(1, 40 - suffix.length)).trimEnd() + suffix
      if (!existing.has(copyName.toLowerCase())) break
    }
    loadMacroIntoEditor(
      {
        name: copyName,
        category: category.trim(),
        mode,
        repeat,
        sideSwitchTakeover: false,
        switchDelayMs: 150,
        lines: activeLines,
      },
      true,
    )
    onSelectMacroName(null)
    onNotify('已生成副本草稿，保存后将加入宏库')
  }

  const deleteCurrentMacro = async () => {
    if (!loadedOriginalName) return
    try {
      await callBackend('macro/delete', { name: loadedOriginalName })
      setDirty(false)
      setConfirmDeleteOpen(false)
      onSelectMacroName(null)
      onNotify(`已删除宏「${loadedOriginalName}」`)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const openInsertModal = (kind: string) => {
    if (activeLines.length >= 1100) {
      onNotify('单个宏最多支持 1100 个步骤', true)
      return
    }
    const init = kind === '点击' ? '点击 左键' : kind === '等待' ? '等待 50' : kind === '移动' ? '移动 0 10' : '按键 A'
    setStepEditIdx(null)
    setStepModalInit(init)
    setStepModalOpen(true)
  }

  const openEditStepModal = (idx: number) => {
    setStepEditIdx(idx)
    setStepModalInit(activeLines[idx] || '按键 A')
    setStepModalOpen(true)
  }

  const handleStepConfirm = (normalized: string) => {
    const lines = [...activeLines]
    if (stepEditIdx !== null) {
      lines[stepEditIdx] = normalized
      updateLines(lines, stepEditIdx)
    } else {
      let targetIdx = lines.length
      if (selectedStepIdx >= 0 && selectedStepIdx < lines.length) {
        if (insertAnchor === 'before') targetIdx = selectedStepIdx
        else if (insertAnchor === 'after') targetIdx = selectedStepIdx + 1
      }
      lines.splice(targetIdx, 0, normalized)
      updateLines(lines, targetIdx)
    }
    if (rawMode) setRawMode(false)
  }

  const moveStep = (idx: number, delta: number) => {
    if (idx < 0 || idx >= steps.length) return
    const target = idx + delta
    if (target < 0 || target >= steps.length) return
    const next = arrayMove(steps, idx, target)
    setSteps(next)
    setRawText(next.map((s) => s.line).join('\n'))
    setSelectedStepIdx(target)
    setDirty(true)
  }

  const deleteStep = (idx: number) => {
    const nextLines = activeLines.filter((_, i) => i !== idx)
    updateLines(nextLines, Math.min(idx, nextLines.length - 1))
  }

  const onDragEnd = (ev: DragEndEvent) => {
    const { active, over } = ev
    if (!over || active.id === over.id) return
    const oldIdx = steps.findIndex((s) => s.uid === active.id)
    const newIdx = steps.findIndex((s) => s.uid === over.id)
    if (oldIdx < 0 || newIdx < 0) return
    const next = arrayMove(steps, oldIdx, newIdx)
    setSteps(next)
    setRawText(next.map((s) => s.line).join('\n'))
    setSelectedStepIdx(newIdx)
    setDirty(true)
  }

  const changeRecording = async (next: boolean) => {
    try {
      if (next) {
        if (rawMode) toggleRawMode()
        focusTestPad()
      }
      const res = await callBackend<{ trailingLines?: string[] }>('macro/setRecording', { recording: next })
      if (next) {
        onNotify('录制中：请在下方测试区按下键盘或鼠标按键（失去焦点自动停止）')
      } else {
        if (res.trailingLines?.length) appendLinesToEditor(res.trailingLines)
        onNotify('录制已停止，请检查序列并保存')
      }
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const sendRecordEvent = async (kind: string, vk = 0, mouseButton = -1) => {
    if (!engine.recording) return
    try {
      const res = await callBackend<{ lines: string[] }>('macro/recordEvent', { kind, vk, mouseButton })
      if (res.lines?.length) appendLinesToEditor(res.lines)
    } catch {
      // Ignore transient capture issues
    }
  }

  const runPreview = async () => {
    try {
      focusTestPad()
      await callBackend('macro/testRun', { macro: buildDraftDto() })
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  function focusTestPad() {
    if (!testPadOpen) flushSync(() => setTestPadOpen(true))
    testPadRef.current?.focus()
  }

  const bindSelectedMacro = async (restore: boolean) => {
    if (!restore && (!loadedOriginalName || dirty)) return
    try {
      await callBackend('binding/assign', {
        profileName: selectedProfile?.name ?? '默认',
        slot: selectedSlot,
        macroName: restore ? '' : loadedOriginalName,
        shortcut: '',
      })
      onNotify(
        restore
          ? `已将「${BUTTON_SLOTS[selectedSlot].label}」恢复系统原功能`
          : `已将「${loadedOriginalName}」绑定到${BUTTON_SLOTS[selectedSlot].label}`,
      )
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const openPackPicker = async (folder: boolean) => {
    try {
      const preview = await callBackend<MacroPackPreviewDto | null>('legacy/pickAndParseG502', { folder })
      if (preview) setPackPreview(preview)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const openPackFolder = async () => {
    try { await callBackend('macro/openPackFolder') } catch (err) { onNotify((err as Error).message, true) }
  }

  const slotTitle = (p: ProfileDto | undefined, slot: number) => {
    if (!p) return '原功能'
    return p.shortcuts[slot] ? `快捷键 · ${p.shortcuts[slot]}` : p.bindings[slot] || '原功能'
  }

  const actionRows = steps.length === 0
    ? <div className="workbench-empty"><Keyboard size={23} /><strong>动作序列为空</strong><span>添加动作，或在测试区录制输入。</span></div>
    : <div className="macro-actions-scroll">
        <div className="macro-action-head"><span>序号</span><span /><span>类型</span><span>动作参数</span><span>操作</span></div>
        <DndContext id="macro-actions-dnd" sensors={sensors} collisionDetection={closestCenter} onDragEnd={onDragEnd}
          accessibility={{ screenReaderInstructions: { draggable: '空格拾取，方向键移动，空格放下，Escape 取消。' } }}>
          <SortableContext items={steps.map((step) => step.uid)} strategy={verticalListSortingStrategy}>
            <div ref={actionListRef}>
              {steps.map((item, idx) => <SortableStepRow key={item.uid} item={item} index={idx} selected={idx === selectedStepIdx}
                canMoveDown={idx < steps.length - 1} onSelect={() => setSelectedStepIdx(idx)}
                onNavigate={(key) => navigateAction(idx, key)}
                onEdit={() => openEditStepModal(idx)} onDelete={() => deleteStep(idx)} onMove={(delta) => moveStep(idx, delta)}
                onDuplicate={() => {
                  if (steps.length >= 1100) { onNotify('单个宏最多支持 1100 个步骤', true); return }
                  const next = [...activeLines]
                  next.splice(idx + 1, 0, item.line)
                  updateLines(next, idx + 1)
                }}
                onUpdateDelay={(ms) => {
                  const next = [...activeLines]
                  next[idx] = '等待 ' + ms
                  updateLines(next, idx)
                }} />)}
            </div>
          </SortableContext>
        </DndContext>
      </div>

  return (
    <Collapsible.Root className="macro-workbench h-full min-h-0" open={runOpen} onOpenChange={setRunOpen} data-editor-view={editorView} data-run-open={runOpen}>
      {/* LEFT: Macro Library Rail */}
      <aside className="library-rail flex flex-col min-h-0 bg-[var(--bg-rail)] border-r border-[var(--hairline)]" aria-label="宏库">
        <div className="library-heading shrink-0">
          <div className="font-bold text-[13.5px] text-[var(--ink-1)]">
            <span>宏库</span>
            <span className="library-count font-mono-num text-[11px] text-[var(--ink-3)] font-normal">{macros.length}/1024</span>
          </div>
          <Button
            size="xs"
            variant="primary"
            onClick={() => guardDiscard(() => {
              openingNewMacro.current = true
              onSelectMacroName(null)
              loadMacroIntoEditor(null, false)
            })}
          >
            <Plus className="w-3.5 h-3.5" /> 新建
          </Button>
        </div>

        <div className="library-tools shrink-0">
          <div className="relative">
            <Search className="w-3.5 h-3.5 text-[var(--ink-3)] absolute left-2.5 top-1/2 -translate-y-1/2 pointer-events-none" />
            <ObsidianInput
              type="text"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              placeholder="搜索宏、分类或宏包"
              aria-label="搜索宏"
              className="w-full pl-8"
            />
          </div>
          <div className="library-pack-tools">
            <DropdownMenu.Root>
              <DropdownMenu.Trigger asChild>
                <Button type="button" size="xs"><FileInput size={14} /> 导入宏包 <ChevronDown size={12} /></Button>
              </DropdownMenu.Trigger>
              <DropdownMenu.Portal>
                <DropdownMenu.Content align="start" sideOffset={5} className="macro-add-menu appearance-menu">
                  <DropdownMenu.Item className="macro-add-menu-item" onSelect={() => void openPackPicker(true)}>
                    <FolderOpen size={15} /> 选择宏包文件夹
                  </DropdownMenu.Item>
                  <DropdownMenu.Item className="macro-add-menu-item" onSelect={() => void openPackPicker(false)}>
                    <FileInput size={15} /> 选择 DAT 或 XML 文件
                  </DropdownMenu.Item>
                </DropdownMenu.Content>
              </DropdownMenu.Portal>
            </DropdownMenu.Root>
            <Button size="xs" variant="ghost" title={engine.macroPackFolder} onClick={() => void openPackFolder()}>
              <FolderOpen size={14} /> 宏包目录
            </Button>
          </div>
          <div className="pack-actions pack-shortcuts">
            {['全部', '收藏', '最近'].map(label => <button key={label} className="pack-tab" aria-pressed={view === label}
              onClick={() => setLibraryView(label)}>{label}</button>)}
            <button className="pack-more ml-auto" title="新建文件夹" aria-label="新建文件夹" onClick={() => manager.run('create')}><FolderPlus size={15} /></button>
            <button className="pack-more" title="批量移动" aria-label="批量移动" onClick={() => manager.run('move')}><FolderInput size={15} /></button>
          </div>
          <Collapsible.Root>
            <Collapsible.Trigger className="macro-disclosure-button" type="button">
              <ChevronDown size={14} /> 按分类筛选 {catFilter !== '__all__' && <span className="macro-filter-status"><span className="sr-only">已应用筛选</span></span>}
            </Collapsible.Trigger>
            <Collapsible.Content className="library-filters">
              <RadixSelect
                value={catFilter}
                onValueChange={setCatFilter}
                options={[
                  { value: '__all__', label: '全部分类' },
                  { value: '__none__', label: '（未分类）' },
                  ...categories.map((c) => ({ value: c, label: c })),
                ]}
                className="min-w-0 h-7 text-[12px]"
              />
            </Collapsible.Content>
          </Collapsible.Root>
          {search.trim() && <span className="text-xs text-[var(--ink-3)]">匹配 {matchCount} 条宏</span>}
        </div>

        <div className="macro-library-scroll flex-1 overflow-y-auto px-2 min-h-0" ref={libraryRef}>
          {libraryRows.length === 0
            ? <p className="workbench-empty">没有匹配的宏</p>
            : <div style={{ height: library.getTotalSize(), position: 'relative' }}>
                {library.getVirtualItems().map((row) => {
                  const item = libraryRows[row.index]
                  return <div key={row.key} className="absolute inset-x-0 top-0" style={{ transform: 'translateY(' + row.start + 'px)', height: row.size }}>
                    {item.type === 'pack' ? <FolderRow {...item} folders={folders} run={manager.run}
                      onToggle={() => setExpandedPacks(prev => {
                        const next = new Set(prev)
                        if (!next.delete(item.name)) next.add(item.name)
                        return next
                      })} /> : <div className={item.macro.pack && view === '全部' ? 'macro-pack-member' : undefined}>
                      <MemberMenu macro={item.macro} run={manager.run}>
                        <MacroLibraryRow macro={item.macro} active={loadedOriginalName === item.macro.name || selectedMacroName === item.macro.name}
                          boundLabels={boundSlotsMap.get(item.macro.name)}
                          onClick={() => guardDiscard(() => {
                            remember(item.macro.name)
                            onSelectMacroName(item.macro.name)
                            loadMacroIntoEditor(item.macro)
                          })} />
                      </MemberMenu>
                    </div>}
                  </div>
                })}
              </div>}
        </div>


        <div className="library-footer shrink-0">
          <div className="grid grid-cols-2 gap-2">
            <Button size="xs" onClick={copyCurrentMacro} disabled={activeLines.length === 0}>
              <Copy className="w-3.5 h-3.5" /> 复制宏
            </Button>
            <Button size="xs" variant="danger" onClick={() => setConfirmDeleteOpen(true)} disabled={!loadedOriginalName}>
              <Trash2 className="w-3.5 h-3.5" /> 删除宏
            </Button>
          </div>

          <Collapsible.Root>
            <Collapsible.Trigger className="macro-disclosure-button" type="button"><ChevronDown size={14} /> 快捷绑定</Collapsible.Trigger>
            <Collapsible.Content className="library-shortcuts">
              <div className="flex items-center justify-between text-[var(--ink-3)]">
                <span className="truncate">方案「{selectedProfile?.name}」直绑</span>
              </div>
              {BUTTON_SLOTS.map((slot, idx) => (
                <button
                  key={slot.value}
                  type="button"
                  onClick={() => onSelectSlot(idx)}
                  className={`w-full flex items-center justify-between px-2.5 py-1 rounded-md text-left cursor-pointer transition-colors ${
                    selectedSlot === idx
                      ? 'bg-[var(--accent-soft)] text-[var(--accent-hi)] border border-[var(--accent)]/40'
                      : 'hover:bg-[var(--bg-hover)] text-[var(--ink-2)] border border-transparent'
                  }`}
                >
                  <span className="font-medium shrink-0">{slot.label.split(' ')[0]}</span>
                  <span className="truncate ml-2 text-[var(--ink-1)]">{slotTitle(selectedProfile, idx)}</span>
                </button>
              ))}
            </Collapsible.Content>
          </Collapsible.Root>
        </div>
      </aside>

      {/* CENTER: Wide Action Sequence Timeline & Docked Test Deck */}
      <section className="macro-main flex flex-col min-h-0 min-w-0 bg-[var(--bg-canvas)]" aria-label="宏工作台">
        <div className="macro-toolbar shrink-0">
          <div className="macro-heading flex items-center justify-between gap-3">
            <div className="macro-fields flex items-center gap-2.5 flex-1 min-w-0">
              <input
                type="text"
                maxLength={40}
                value={name}
                onChange={(e) => {
                  setName(e.target.value)
                  setDirty(true)
                }}
                placeholder="输入宏名称"
                aria-label="宏名称"
                className="w-0 flex-1 min-w-[120px] pr-2 bg-transparent border-b border-transparent focus:border-[var(--accent)] text-[17px] font-bold text-[var(--ink-1)] py-0.5 focus:outline-none select-text"
              />
            </div>

            <div className="macro-edit-buttons flex items-center gap-2 shrink-0">
              <Collapsible.Trigger asChild>
                <Button size="sm" aria-label="运行与绑定"><PanelRight size={15} /> 运行与绑定</Button>
              </Collapsible.Trigger>
              <Button size="sm" variant="primary" onClick={saveMacro} disabled={saving || engine.recording} title="保存宏 · Ctrl+S">
                <Save className="w-3.5 h-3.5" /> {saving ? '正在保存' : '保存宏'}
              </Button>
            </div>
          </div>

          <div className="editor-viewbar">
            <SegmentedControl label="宏编辑视图" value={rawMode ? '' : editorView} options={MACRO_VIEWS} onValueChange={setView} />
            <div className="macro-view-tools">
              {editorView === 'timeline' && !rawMode && <Button size="sm" variant="ghost"
                aria-expanded={inspectorVisible} onClick={() => setInspectorVisible(!inspectorVisible)}>
                {inspectorVisible ? '折叠属性' : '展开属性'}
              </Button>}
              <Button size="sm" variant="ghost" onClick={toggleRawMode} disabled={engine.recording}>
                <Code2 size={15} /> {rawMode ? '步骤视图' : '文本编辑'}
              </Button>
            </div>
          </div>
          <Collapsible.Root>
            <div className="macro-action-tools">
              <DropdownMenu.Root modal={false}>
                <DropdownMenu.Trigger asChild>
                  <Button size="sm" aria-label="添加动作"><Plus size={15} /> 添加动作 <ChevronDown size={13} /></Button>
                </DropdownMenu.Trigger>
                <DropdownMenu.Portal>
                  <DropdownMenu.Content align="start" sideOffset={5} className="macro-add-menu appearance-menu">
                    {INSERT_ACTIONS.map(({ kind, label, icon: Icon }) => (
                      <DropdownMenu.Item key={kind} data-macro-action={kind} className="macro-add-menu-item" onSelect={() => openInsertModal(kind)}>
                        <Icon size={15} /> {label}
                      </DropdownMenu.Item>
                    ))}
                  </DropdownMenu.Content>
                </DropdownMenu.Portal>
              </DropdownMenu.Root>
              <Collapsible.Trigger className="macro-disclosure-button" type="button"><ChevronDown size={14} /> 编辑选项</Collapsible.Trigger>
              {!rawMode && <Button ref={actionSearchButton} size="xs" variant="ghost" aria-label="查找动作" title="查找动作"
                aria-expanded={actionSearchOpen} aria-controls={actionSearchOpen ? 'macro-action-find' : undefined}
                onClick={() => actionSearchOpen ? closeActionSearch() : setActionSearchOpen(true)}><Search size={15} /></Button>}
              <span className="macro-summary font-mono-num">{summary.count} 步{summary.totalDelayMs > 0 && ` · 等待 ${summary.totalDelayMs} ms`}</span>
              <span className="macro-save-status" data-dirty={dirty} aria-live="polite">{dirty ? '未保存' : loadedOriginalName ? '已保存' : '新建草稿'}</span>
            </div>
            <Collapsible.Content className="macro-extra-options">
              <ObsidianInput aria-label="宏分类" placeholder="宏分类" maxLength={40} value={category}
                onChange={(event) => { setCategory(event.target.value); setDirty(true) }} />
              <RadixSelect label="插入位置" value={insertAnchor} options={[
                { value: 'before', label: '插入到当前项前' }, { value: 'after', label: '插入到当前项后' }, { value: 'end', label: '插入到末尾' },
              ]} onValueChange={(value) => {
                if (value === 'before' || value === 'after' || value === 'end') setInsertAnchor(value)
              }} />
              {!rawMode && <div className="flex gap-1.5">
                <Button size="sm" onClick={() => moveStep(selectedStepIdx, -1)} disabled={selectedStepIdx <= 0} aria-label="上移选中步"><ArrowUp size={15} /></Button>
                <Button size="sm" onClick={() => moveStep(selectedStepIdx, 1)} disabled={selectedStepIdx < 0 || selectedStepIdx >= steps.length - 1} aria-label="下移选中步"><ArrowDown size={15} /></Button>
              </div>}
            </Collapsible.Content>
          </Collapsible.Root>
        </div>

        {!rawMode && actionSearchOpen && <div id="macro-action-find" className="macro-action-find" role="search" aria-label="当前宏的动作">
          <Search size={14} aria-hidden="true" />
          <ObsidianInput type="search" autoFocus value={actionQuery} aria-label="查找动作文本"
            placeholder="输入动作或参数，按 Enter 定位"
            onChange={(event) => setActionQuery(event.target.value)}
            onKeyDown={(event) => {
              if (event.nativeEvent.isComposing) return
              if (event.key === 'Enter') { event.preventDefault(); jumpToActionMatch(event.shiftKey ? -1 : 1) }
              if (event.key === 'Escape') { event.preventDefault(); closeActionSearch() }
            }} />
          <span role="status">{actionQuery.trim() ? actionMatches.length
            ? actionMatchIndex < 0 ? `${actionMatches.length} 项` : `${actionMatchIndex + 1} / ${actionMatches.length}`
            : '无匹配' : ''}</span>
          <Button size="xs" variant="ghost" aria-label="上一匹配动作" disabled={!actionMatches.length} onClick={() => jumpToActionMatch(-1)}><ChevronLeft size={14} /></Button>
          <Button size="xs" variant="ghost" aria-label="下一匹配动作" disabled={!actionMatches.length} onClick={() => jumpToActionMatch(1)}><ChevronRight size={14} /></Button>
          <Button size="xs" variant="ghost" aria-label="关闭动作查找" onClick={closeActionSearch}><X size={14} /></Button>
        </div>}
        <div className="macro-edit-surface flex-1 min-h-0">
          {rawMode
            ? <textarea aria-label="动作文本" value={rawText} onChange={(event) => { setRawText(event.target.value); setDirty(true) }}
                spellCheck={false} placeholder="每行一条动作指令，例如：按键 Ctrl+C"
                className="macro-raw font-mono-num" />
            : editorView === 'quick' || !inspectorVisible
              ? <div className="macro-sequence-stack">
                  {editorView === 'timeline' && <MacroTimeline lines={activeLines} selected={selectedStepIdx} select={selectTimelineStep} />}
                  {actionRows}
                </div>
              : <Group orientation="horizontal" className="timeline-panels" id="macro-timeline-panels">
                  <Panel defaultSize="70%" minSize="52%" id="timeline-main">
                    <div className="macro-sequence-stack" data-timeline-mode="true">
                      <MacroTimeline lines={activeLines} selected={selectedStepIdx} select={selectTimelineStep} />
                      {actionRows}
                    </div>
                  </Panel>
                  <Separator className="timeline-separator" aria-label="调整动作属性栏宽度" />
                  <Panel defaultSize="30%" minSize="166px" maxSize="43%" id="timeline-properties">
                    {steps[selectedStepIdx] ? <ActionInspector key={steps[selectedStepIdx].uid + steps[selectedStepIdx].line}
                      line={steps[selectedStepIdx].line} index={selectedStepIdx} time={timing?.items.find((item) => item.index === selectedStepIdx)}
                      apply={(line) => {
                        const next = [...activeLines]
                        next[selectedStepIdx] = line
                        updateLines(next, selectedStepIdx)
                      }} edit={() => openEditStepModal(selectedStepIdx)} />
                    : <p className="workbench-empty">选择动作查看属性</p>}
                  </Panel>
                </Group>}
        </div>


        {/* Docked Recording & Live Test Pad */}
        <Collapsible.Root open={testPadOpen} onOpenChange={setTestPadOpen} className="macro-transport shrink-0">
          <div className="flex items-center justify-between gap-2 flex-wrap">
            <div className="flex items-center gap-2">
              <Button
                size="sm"
                variant={engine.recording ? 'danger' : 'default'}
                onMouseDown={(event) => {
                  if (engine.recording) event.preventDefault()
                }}
                onClick={() => void changeRecording(!engine.recording)}
              >
                <Radio size={15} />
                {engine.recording ? '结束录制' : '开始录制'}
              </Button>
              <Button size="sm" onClick={runPreview} disabled={activeLines.length === 0 || engine.recording}>
                <Play className="w-3.5 h-3.5" /> 试运行
              </Button>
              {engine.runningName && <Button size="sm" onClick={() => void callBackend('macro/stopRun').catch((err: Error) => onNotify(err.message, true))}>
                <Square className="w-3 h-3" /> 停止
              </Button>}
            </div>
            <Collapsible.Trigger type="button" aria-label="录制与试运行测试区" className="macro-disclosure-button" disabled={engine.recording || !!engine.runningName}>
              <ChevronDown size={14} /> 测试区
            </Collapsible.Trigger>
          </div>

          <Collapsible.Content className="macro-test-content">
            <textarea
              ref={testPadRef}
              aria-label="录制与试运行测试区"
              value={testPadText}
              onChange={(e) => setTestPadText(e.target.value)}
              onKeyDown={(e) => {
                if (!engine.recording) return
                e.preventDefault()
                void sendRecordEvent('keydown', e.keyCode)
              }}
              onKeyUp={(e) => {
                if (!engine.recording) return
                e.preventDefault()
                void sendRecordEvent('keyup', e.keyCode)
              }}
              onMouseDown={(e) => {
                if (!engine.recording) return
                e.preventDefault()
                void sendRecordEvent('mousedown', 0, e.button)
              }}
              onBlur={() => {
                if (engine.recording) void changeRecording(false)
              }}
              rows={2}
              placeholder={
                engine.recording
                  ? '正在录制输入（请直接在框内按键或点击，点击其他区域自动结束）…'
                  : '在此查看试运行输出，或输入用于测试的文字'
              }
              className={`w-full resize-none rounded-lg px-3 py-2 text-[12.5px] font-mono-num bg-[var(--bg-input)] border select-text focus:outline-none ${
                engine.recording
                  ? 'border-[var(--danger)]/70 ring-1 ring-[var(--danger)]/35 text-[var(--danger)]'
                  : 'border-[var(--hairline-strong)] focus:border-[var(--accent)] text-[var(--ink-1)] placeholder:text-[var(--ink-3)]'
              }`}
            />
            <p>试运行最多 20 轮或 15 秒，持续模式只试跑 1 轮。</p>
          </Collapsible.Content>
        </Collapsible.Root>
      </section>

      {/* RIGHT: Trigger Mode & Entity Binding Rail */}
      <Collapsible.Content asChild>
        <aside className="run-rail flex flex-col min-h-0" aria-label="运行方式与按键绑定">
          <div className="px-4 py-3 border-b border-[var(--hairline)] flex items-center justify-between shrink-0">
            <span className="font-bold text-[13.5px] text-[var(--ink-1)]">运行方式与按键绑定</span>
            <Collapsible.Trigger asChild><Button size="xs" variant="ghost" aria-label="收起运行与绑定"><X size={15} /></Button></Collapsible.Trigger>
          </div>

          <div className="flex-1 overflow-y-auto p-3 space-y-3 min-h-0">
            <div>
              <div className="text-[12px] font-semibold text-[var(--ink-2)] mb-2">循环与触发模式</div>
              <RadixSelect label="运行方式" value={mode} options={MODE_OPTIONS.map(({ id, title }) => ({ value: id, label: title }))}
                className="w-full" onValueChange={(value) => {
                  setMode(value)
                  if (value !== '按住执行') setSideSwitchTakeover(false)
                  setDirty(true)
                }} />
              <p className="macro-mode-hint">{MODE_OPTIONS.find((option) => option.id === mode)?.desc}</p>

              {mode === '定次循环' && (
                <div className="mt-2.5 flex items-center justify-between px-3 py-2 rounded-lg bg-[var(--bg-input)] border border-[var(--hairline-strong)]">
                  <span className="text-[12.5px] text-[var(--ink-2)]">循环次数 (1–65535)</span>
                  <ObsidianInput
                    type="number"
                    min={1}
                    max={65535}
                    value={repeat}
                    onChange={(e) => {
                      setRepeat(Math.max(1, Math.min(65535, Number(e.target.value) || 1)))
                      setDirty(true)
                    }}
                    className="w-20 h-7 text-center font-mono-num text-[var(--accent-hi)] font-bold"
                  />
                </div>
              )}
            </div>

            <div className="h-px bg-[var(--hairline)]" />

            {/* Direct Entity Binding */}
            <div className="space-y-2.5">
              <div className="flex items-center justify-between">
                <span className="text-[12.5px] font-bold text-[var(--ink-1)] flex items-center gap-1.5">
                  <Link2 className="w-4 h-4 text-[var(--accent)]" /> 实体按键绑定
                </span>
                <Button
                  size="xs"
                  variant={engine.capturing ? 'warn' : 'default'}
                  onClick={() => void callBackend(engine.capturing ? 'binding/cancelCapture' : 'binding/startCapture').catch((err: Error) => onNotify(err.message, true))}
                >
                  {engine.capturing ? '取消识别' : '识别实体键'}
                </Button>
              </div>

              <RadixSelect
                value={String(selectedSlot)}
                onValueChange={(v) => onSelectSlot(Number(v))}
                options={BUTTON_SLOTS}
                className="w-full"
              />

              <div className="p-3 rounded-lg bg-[var(--bg-input)] border border-[var(--hairline)] space-y-1.5 text-[12px]">
                <div className="flex justify-between gap-2">
                  <span className="text-[var(--ink-3)] shrink-0">编辑方案 ({selectedProfile?.name})</span>
                  <span className="text-[var(--ink-1)] font-medium truncate">
                    {slotTitle(selectedProfile, selectedSlot)}
                  </span>
                </div>
                {activeProfile && activeProfile.name !== selectedProfile?.name && (
                  <div className="flex justify-between gap-2">
                    <span className="text-[var(--ink-3)] shrink-0">当前生效 ({activeProfile.name})</span>
                    <span className="text-[var(--ok)] truncate">
                      {slotTitle(activeProfile, selectedSlot)}
                    </span>
                  </div>
                )}
              </div>

              <div className="grid grid-cols-2 gap-2">
                <Button
                  size="sm"
                  variant="primary"
                  disabled={!loadedOriginalName || dirty}
                  onClick={() => void bindSelectedMacro(false)}
                  title={dirty ? '请先保存宏修改后再绑定' : undefined}
                >
                  绑定此宏
                </Button>
                <Button size="sm" onClick={() => void bindSelectedMacro(true)}>
                  <RotateCcw className="w-3.5 h-3.5" /> 恢复原功能
                </Button>
              </div>
              {dirty && (
                <p className="text-[12px] text-[var(--warn)]">当前宏有未保存更改，点击顶部「保存宏」后即可绑定。</p>
              )}
            </div>

            <div className="h-px bg-[var(--hairline)]" />

            {/* Honest RC4 Safety Boundary Footnote (No fake enable switch) */}
            <Collapsible.Root>
              <Collapsible.Trigger className="macro-disclosure-button" type="button"><ChevronDown size={14} /><Lock size={13} /> 左键接管保护</Collapsible.Trigger>
              <Collapsible.Content className="space-y-2 py-1.5">
                <p className="text-[12px] text-[var(--ink-3)] leading-relaxed">
                  为避免输入重叠造成按键卡死，临时左键接管功能已在底层停用。
                  {sideSwitchTakeover && ' 此宏保留旧兼容标记，运行时按普通模式执行。'}
                </p>
                {sideSwitchTakeover && (
                  <Button
                    size="xs"
                    onClick={() => {
                      setSideSwitchTakeover(false)
                      setDirty(true)
                    }}
                  >
                    清除旧兼容标记
                  </Button>
                )}
              </Collapsible.Content>
            </Collapsible.Root>
          </div>
        </aside>
      </Collapsible.Content>

      {/* Modals */}
      <StepEditorModal
        open={stepModalOpen}
        onOpenChange={setStepModalOpen}
        initialLine={stepModalInit}
        onConfirm={handleStepConfirm}
      />

      {manager.dialog}
      {packPreview && <MacroPackImportModal
        macros={macros} profiles={profiles} history={history}
        onOpenChange={(open) => { if (!open) setPackPreview(null) }}
        preview={packPreview}
        onImported={(res) => {
          if (res.linked) {
            onNotify('已更新「' + res.packName + '」的来源目录')
          } else if (res.addedCount === 0) {
            onNotify('所选宏均已存在，无需重复导入')
          } else {
            setSearch('')
            setLibraryView('全部')
            setCatFilter('__all__')
            setExpandedPacks(prev => {
              const next = new Set(prev)
              next.delete(res.packName)
              return next
            })
            libraryRef.current?.scrollTo({ top: 0 })
            onNotify(`「${res.packName}」已导入 ${res.addedCount} 条宏（跳过重复 ${res.skippedCount} 条）`)
          }
        }}
      />}

      <ModalDialog
        open={confirmDiscardOpen}
        onOpenChange={setConfirmDiscardOpen}
        title="放弃未保存的宏编辑？"
        description="当前正在编辑的宏动作或设置尚未保存。"
        maxWidthClass="max-w-sm"
      >
        <div className="flex justify-end gap-2 mt-2">
          <Button onClick={() => setConfirmDiscardOpen(false)}>继续编辑</Button>
          <Button
            variant="danger"
            onClick={() => {
              setConfirmDiscardOpen(false)
              setDirty(false)
              pendingAction?.()
            }}
          >
            放弃并切换
          </Button>
        </div>
      </ModalDialog>

      <ModalDialog
        open={confirmDeleteOpen}
        onOpenChange={setConfirmDeleteOpen}
        title={`删除宏「${loadedOriginalName}」？`}
        description="所有引用此宏的实体鼠标按键将自动恢复为系统原生功能。"
        maxWidthClass="max-w-sm"
      >
        <div className="flex justify-end gap-2 mt-2">
          <Button onClick={() => setConfirmDeleteOpen(false)}>取消</Button>
          <Button variant="danger" onClick={() => void deleteCurrentMacro()}>
            确认删除
          </Button>
        </div>
      </ModalDialog>
    </Collapsible.Root>
  )
}
