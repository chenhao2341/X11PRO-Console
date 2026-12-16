import { hardwareMetrics } from './lib/deviceEvidence'
import React, { Activity as ReactActivity, lazy, Suspense, useEffect, useLayoutEffect, useRef, useState } from 'react'
import { animate } from 'motion/mini'
import { LayoutGroup } from 'motion/react'
import * as m from 'motion/react-m'
import {
  Activity,
  Battery,
  Check,
  CircleAlert,
  FolderCog,
  Gauge,
  House,
  Minus,
  MousePointerClick,
  PauseCircle,
  PlayCircle,
  Search,
  Settings2,
  Square,
  Copy,
  Wifi,
  X,
  Zap,
} from 'lucide-react'
import { callBackend, isWebViewHosted, subscribeHostEvents } from './lib/bridge'
import type {
  DeviceReadingDto,
  DiagnosticLogDto,
  MotionStateDto,
  NavTab,
  SessionSnapshotDto,
  WindowStateDto,
} from './types/driver'
import { Button } from './components/ui/Controls'
import { AppearanceMenu } from './components/AppearanceMenu'
import { PreferencesDialog } from './components/PreferencesDialog'
import type { CommandGroup } from './components/CommandPalette'
import { applyAppearance, appearances, readAppearance, type Appearance } from './lib/appearance'
import { InterfaceMotion, readMotionPreference, saveMotionPreference, useInterfaceMotion, type MotionPreference } from './lib/interfaceMotion'
import { productColors, readProductColor, saveProductColor, type ProductColor } from './lib/productImages'
import { HomePage } from './pages/HomePage'

const pageLoaders = {
  macro: () => import('./pages/MacroStudioPage').then((module) => ({ default: module.MacroStudioPage })),
  buttons: () => import('./pages/KeyBindingsPage').then((module) => ({ default: module.KeyBindingsPage })),
  performance: () => import('./pages/PerformancePage').then((module) => ({ default: module.PerformancePage })),
  profiles: () => import('./pages/ProfilesPage').then((module) => ({ default: module.ProfilesPage })),
  diagnostics: () => import('./pages/DiagnosticsPage').then((module) => ({ default: module.DiagnosticsPage })),
}
const loadCommandPalette = () => import('./components/CommandPalette')
const CommandPalette = lazy(loadCommandPalette)
const MacroStudioPage = lazy(pageLoaders.macro)
const KeyBindingsPage = lazy(pageLoaders.buttons)
const PerformancePage = lazy(pageLoaders.performance)
const ProfilesPage = lazy(pageLoaders.profiles)
const DiagnosticsPage = lazy(pageLoaders.diagnostics)

const navItems = [
  { id: 'home', label: '主界面', icon: House, terms: ['设备总览', '设备', 'home'] },
  { id: 'macro', label: '宏工作台', icon: Zap, terms: ['编辑器', '时间轴', 'macro'] },
  { id: 'buttons', label: '按键绑定', icon: MousePointerClick, terms: ['快捷键', '侧键', 'mapping'] },
  { id: 'performance', label: '性能设置', icon: Gauge, terms: ['DPI', '灵敏度', '回报率', 'Hz', '测量'] },
  { id: 'profiles', label: '配置管理', icon: FolderCog, terms: ['方案', '关联应用', '导入导出', 'XML'] },
  { id: 'diagnostics', label: '诊断与关于', icon: Activity, terms: ['日志', '报告', '版本', 'diagnostics'] },
] as const

const easeOut = [.23, 1, .32, 1] as const

function preload(tab: NavTab) {
  if (tab !== 'home') void pageLoaders[tab]().catch(() => {})
}

function WorkspaceSurface({ animateEntry, children }: { animateEntry: boolean; children: React.ReactNode }) {
  const ref = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    if (!animateEntry || !ref.current) return
    const playback = animate(ref.current, {
      opacity: [.72, 1],
      transform: ['translateY(4px)', 'translateY(0px)'],
    }, { duration: .16, ease: easeOut })
    return () => playback.cancel()
  }, [animateEntry])
  return <div ref={ref} className="workspace-page">{children}</div>
}

export function App() {
  const [motionPreference, setMotionPreference] = useState(readMotionPreference)
  function changeMotion(preference: MotionPreference) {
    saveMotionPreference(preference)
    setMotionPreference(preference)
  }

  return <InterfaceMotion preference={motionPreference}>
    <DesktopConsole motionPreference={motionPreference} onMotionPreferenceChange={changeMotion} />
  </InterfaceMotion>
}

function DesktopConsole({ motionPreference, onMotionPreferenceChange }: {
  motionPreference: MotionPreference
  onMotionPreferenceChange: (value: MotionPreference) => void
}) {
  const [snapshot, setSnapshot] = useState<SessionSnapshotDto | null>(null)
  const [windowState, setWindowState] = useState<WindowStateDto>({
    maximized: false,
    width: 1380,
    height: 860,
    dpiScale: 1,
  })
  const [loadError, setLoadError] = useState<string>('')
  const [{ activeTab, opened, pointer }, setNavigation] = useState<{
    activeTab: NavTab
    opened: NavTab[]
    pointer: boolean
  }>({ activeTab: 'home', opened: ['home'], pointer: false })
  const [appearance, setAppearance] = useState(readAppearance)
  const [productColor, setProductColor] = useState(readProductColor)
  const motionEnabled = useInterfaceMotion()
  const [macroDirty, setMacroDirty] = useState(false)
  const [selectedMacroName, setSelectedMacroName] = useState<string | null>(null)
  const [selectedSlot, setSelectedSlot] = useState<number>(1)
  const [physicalSlot, setPhysicalSlot] = useState<{ slot: number } | null>(null)
  const [commandOpen, setCommandOpen] = useState(false)
  const [commandLoaded, setCommandLoaded] = useState(false)
  const [preferencesOpen, setPreferencesOpen] = useState(false)
  const commandButton = useRef<HTMLButtonElement>(null)
  const commandReturnFocus = useRef<HTMLElement | null>(null)
  const preferencesButton = useRef<HTMLButtonElement>(null)
  const [macroRequest, setMacroRequest] = useState<{ name: string; token: number } | null>(null)
  const requestId = useRef(0)
  const [toast, setToast] = useState<{ id: number; text: string; isError: boolean } | null>(null)
  const toastId = useRef(0)

  const dragPendingRef = useRef<{ active: boolean; x: number; y: number }>({ active: false, x: 0, y: 0 })

  function setActiveTab(tab: NavTab, byPointer = false) {
    preload(tab)
    setNavigation((current) => current.activeTab === tab ? current : {
      activeTab: tab,
      opened: current.opened.includes(tab) ? current.opened : [...current.opened, tab],
      pointer: byPointer,
    })
  }

  function changeAppearance(next: Appearance) {
    applyAppearance(next, true)
    setAppearance(next)
  }

  function changeProductColor(next: ProductColor) {
    setProductColor(next)
    saveProductColor(next)
  }

  const notify = (text: string, isError = false) => {
    setToast({ id: ++toastId.current, text, isError })
  }

  useEffect(() => {
    if (!toast || toast.isError) return
    const t = window.setTimeout(() => setToast(null), 3800)
    return () => window.clearTimeout(t)
  }, [toast])

  useEffect(() => {
    if (!physicalSlot) return
    const timer = window.setTimeout(() => setPhysicalSlot(null), 2400)
    return () => window.clearTimeout(timer)
  }, [physicalSlot])

  useEffect(() => {
    if (!isWebViewHosted()) {
      setLoadError('当前页面未运行在 X11PRO.exe 桌面宿主窗口中（WebView2 通信桥未就绪）。')
      return
    }

    let active = true
    void callBackend<SessionSnapshotDto>('session/getSnapshot')
      .then((snap) => {
        if (!active) return
        setSnapshot(snap)
        if (snap.window) setWindowState(snap.window)
        if (snap.uiDraftJson) {
          try {
            const restored = JSON.parse(snap.uiDraftJson) as { tab?: NavTab; macro?: string; slot?: number }
            const restoredTab = navItems.find(({ id }) => id === restored.tab)
            if (restoredTab) setActiveTab(restoredTab.id)
            if (typeof restored.macro === 'string') setSelectedMacroName(restored.macro)
            if (typeof restored.slot === 'number' && Number.isInteger(restored.slot) && restored.slot >= 0 && restored.slot <= 2) setSelectedSlot(restored.slot)
          } catch {
            // Ignore malformed draft
          }
        } else if (snap.macros.length > 0) {
          setSelectedMacroName(snap.macros.find(macro => !macro.pack)?.name ?? null)
        }
        if (snap.recoveryNotice) notify(snap.recoveryNotice, true)
      })
      .catch((err: Error) => {
        if (active) setLoadError(err.message)
      })

    const unsub = subscribeHostEvents((msg) => {
      if (msg.type === 'session/snapshot') {
        const nextSnap = msg.payload as SessionSnapshotDto
        setSnapshot(nextSnap)
        if (nextSnap.window) setWindowState(nextSnap.window)
      } else if (msg.type === 'window/state') {
        setWindowState(msg.payload as WindowStateDto)
      } else if (msg.type === 'engine/state') {
        setSnapshot((prev) => (prev ? { ...prev, engine: msg.payload as SessionSnapshotDto['engine'] } : prev))
      } else if (msg.type === 'device/reading') {
        setSnapshot((prev) => (prev ? { ...prev, device: msg.payload as DeviceReadingDto } : prev))
      } else if (msg.type === 'motion/sample') {
        setSnapshot((prev) => (prev ? { ...prev, motion: msg.payload as MotionStateDto } : prev))
      } else if (msg.type === 'diagnostics/log') {
        const entry = msg.payload as DiagnosticLogDto
        setSnapshot((prev) =>
          prev ? { ...prev, diagnostics: [...prev.diagnostics.slice(-149), entry] } : prev,
        )
      } else if (msg.type === 'capture/button') {
        const p = msg.payload as { slot: number; name: string }
        setSelectedSlot(p.slot)
        setPhysicalSlot({ slot: p.slot })
        notify(`已识别物理按键：${p.name}`)
      } else if (msg.type === 'capture/timeout') {
        const p = msg.payload as { message: string }
        notify(p.message, true)
      } else if (msg.type === 'engine/toast') {
        const p = msg.payload as { message: string }
        notify(p.message, false)
      } else if (msg.type === 'record/steps') {
        window.dispatchEvent(new CustomEvent('x11-recorded-steps', { detail: msg.payload }))
      }
    })

    return () => {
      active = false
      unsub()
    }
  }, [])

  useEffect(() => {
    const onCommand = (event: KeyboardEvent) => {
      if (event.defaultPrevented || event.isComposing || !(event.ctrlKey || event.metaKey) || event.altKey || event.repeat || event.key.toLowerCase() !== 'k') return
      if (!commandOpen && document.querySelector('[role="dialog"][data-state="open"]')) return
      event.preventDefault()
      if (commandOpen) setCommandOpen(false)
      else openCommand()
    }
    window.addEventListener('keydown', onCommand)
    return () => window.removeEventListener('keydown', onCommand)
  }, [commandOpen])

  function openCommand() {
    commandReturnFocus.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
    setCommandLoaded(true)
    setCommandOpen(true)
  }

  const sessionLoaded = snapshot !== null
  // Persist selected tab/macro/slot cleanly across tray hide-dispose-restore
  useEffect(() => {
    if (!sessionLoaded || !isWebViewHosted()) return
    const timer = window.setTimeout(() => {
      void callBackend('ui/draftSync', {
        draftJson: JSON.stringify({ tab: activeTab, macro: selectedMacroName, slot: selectedSlot }),
      }).catch(() => {})
    }, 200)
    return () => window.clearTimeout(timer)
  }, [activeTab, selectedMacroName, selectedSlot, sessionLoaded])

  useEffect(() => {
    if (isWebViewHosted()) void callBackend('ui/setMacroDirty', { dirty: macroDirty }).catch(() => {})
  }, [macroDirty])

  useEffect(() => {
    if (isWebViewHosted()) void callBackend('ui/setTrayAppearance', { appearance }).catch(() => {})
  }, [appearance])

  // Native Win32 Frameless Drag + DoubleClick Maximize + System Menu
  const handleTitleMouseDown = (e: React.MouseEvent<HTMLElement>) => {
    if (e.button !== 0) return
    const target = e.target as HTMLElement
    if (target.closest('button, input, select, a, [data-no-drag="true"]')) return
    dragPendingRef.current = { active: true, x: e.clientX, y: e.clientY }
  }

  const handleTitleMouseMove = (e: React.MouseEvent<HTMLElement>) => {
    if (!dragPendingRef.current.active) return
    if ((e.buttons & 1) !== 1) {
      dragPendingRef.current.active = false
      return
    }
    const dx = e.clientX - dragPendingRef.current.x
    const dy = e.clientY - dragPendingRef.current.y
    if (dx * dx + dy * dy >= 16) {
      dragPendingRef.current.active = false
      void callBackend('window/startDrag').catch(() => {})
    }
  }

  const handleTitleMouseUp = () => {
    dragPendingRef.current.active = false
  }

  const handleTitleDoubleClick = (e: React.MouseEvent<HTMLElement>) => {
    const target = e.target as HTMLElement
    if (target.closest('button, input, select, a, [data-no-drag="true"]')) return
    dragPendingRef.current.active = false
    void callBackend('window/toggleMaximize').catch(() => {})
  }

  const handleTitleContextMenu = (e: React.MouseEvent<HTMLElement>) => {
    const target = e.target as HTMLElement
    if (target.closest('button, input, select, a, [data-no-drag="true"]')) return
    e.preventDefault()
    void callBackend('window/systemMenu', { x: Math.round(e.screenX), y: Math.round(e.screenY) }).catch(() => {})
  }

  if (loadError) {
    return (
      <div className="h-screen w-screen flex flex-col items-center justify-center bg-[var(--bg-frame)] text-[var(--ink-1)] p-8 text-center">
        <div className="max-w-md p-6 rounded-xl bg-[var(--bg-rail)] border border-[var(--hairline-strong)] space-y-3 shadow-2xl">
          <div className="flex items-center justify-center gap-2.5 text-[16px] font-bold">
            <img className="brand-mark-tile" src="/brand-mark.svg" alt="" width={22} height={22} draggable={false} />
            <span>X11PRO Console 未连接</span>
          </div>
          <p className="text-[13px] text-[var(--ink-2)]">{loadError}</p>
          <p className="text-[12px] text-[var(--ink-3)]">请直接运行打包后的桌面程序 `X11PRO.exe`。</p>
        </div>
      </div>
    )
  }

  if (!snapshot) {
    return (
      <div className="h-screen w-screen flex flex-col gap-3 items-center justify-center bg-[var(--bg-frame)] text-[var(--ink-2)] text-[13px]">
        <img className="brand-mark-tile" src="/brand-mark.svg" alt="" width={28} height={28} draggable={false} />
        <span>正在加载 X11PRO Console…</span>
      </div>
    )
  }

  const { engine, device, macros, profiles, motion, diagnostics } = snapshot
  const { dpi, hz, percent } = hardwareMetrics(device)

  async function invoke(action: string, payload?: Record<string, unknown>) {
    try { await callBackend(action, payload) }
    catch (error) { notify((error as Error).message, true) }
  }

  const commandGroups: CommandGroup[] = commandOpen ? [
    { title: '工作区', actions: navItems.map(({ id, label, icon, terms }) => ({
      id: 'page-' + id, label, icon, keywords: [...terms], current: id === activeTab, run: () => setActiveTab(id),
    })) },
    { title: '宏库', actions: macros.map((macro) => ({
      id: 'macro-' + macro.name, label: macro.name, icon: Zap, keywords: [macro.category, macro.pack ?? ''], run: () => {
        setMacroRequest({ name: macro.name, token: ++requestId.current })
        setActiveTab('macro')
      },
    })) },
    { title: '外观', actions: [
      { id: 'preferences', label: '软件偏好', icon: Settings2, keywords: ['设置', '主题', '减少动效'], run: () => setPreferencesOpen(true) },
      ...appearances.map(({ id, label }) => ({
        id: 'appearance-' + id, label, keywords: ['切换外观', '主题', ...(id === 'black' ? ['纯黑'] : [])],
        current: id === appearance, run: () => changeAppearance(id),
      })),
      ...productColors.map(({ id, label }) => ({
        id: 'product-color-' + id, label: '外壳 · ' + label, keywords: ['外壳配色', label],
        current: id === productColor, run: () => changeProductColor(id),
      })),
    ] },
    { title: '操作', actions: [
      { id: 'refresh-device', label: '刷新设备读数', run: () => void invoke('device/refresh') },
      { id: 'copy-report', label: '复制诊断报告', run: () => {
        void callBackend('diagnostics/copyReport')
          .then(() => notify('已复制诊断报告'), (error: Error) => notify(error.message, true))
      } },
      { id: 'pause-mapping', label: engine.paused ? '启用映射' : '暂停映射', icon: PauseCircle, run: () => void invoke('engine/togglePause') },
      { id: 'emergency-stop', label: '紧急停止', icon: Square, run: () => void invoke('engine/emergencyStop') },
    ] },
  ] : []

  const animateEntry = pointer && motionEnabled

  function workspace(id: NavTab, children: React.ReactNode) {
    if (!opened.includes(id)) return null
    return (
      <ReactActivity key={id} mode={activeTab === id ? 'visible' : 'hidden'}>
        <WorkspaceSurface animateEntry={activeTab === id && animateEntry}>
          <Suspense fallback={<p className="workbench-empty h-full">正在打开工作区…</p>}>{children}</Suspense>
        </WorkspaceSurface>
      </ReactActivity>
    )
  }

  return (
    <div className="desktop-shell">
      <header className="desktop-caption" onMouseDown={handleTitleMouseDown} onMouseMove={handleTitleMouseMove}
        onMouseUp={handleTitleMouseUp} onDoubleClick={handleTitleDoubleClick} onContextMenu={handleTitleContextMenu}>
        <div className="caption-brand" aria-label="X11PRO Console" title={snapshot.appVersion}>
          <img className="brand-mark-tile" src="/brand-mark.svg" alt="" width={22} height={22} draggable={false} />
          <strong>X11PRO <span>Console</span></strong>
        </div>
        <div className="caption-spacer" />
        <div className="caption-tools">
          <button ref={commandButton} type="button" className="caption-tool caption-search" aria-label="命令面板" title="命令面板 · Ctrl+K"
            aria-keyshortcuts="Control+K" onPointerEnter={() => void loadCommandPalette().catch(() => {})} onFocus={() => void loadCommandPalette().catch(() => {})}
            onClick={openCommand}><Search size={15} /><span>查找命令</span><kbd>Ctrl K</kbd></button>
          <AppearanceMenu appearance={appearance} onChange={changeAppearance} productColor={productColor} onProductColorChange={changeProductColor} />
          <button ref={preferencesButton} type="button" className="caption-tool" aria-label="软件偏好" title="软件偏好"
            onClick={() => setPreferencesOpen(true)}><Settings2 size={16} /></button>
          <Button size="xs" className="caption-operation" aria-label={engine.paused ? '启用映射' : '暂停映射'}
            title={engine.paused ? '启用映射' : '暂停映射'} variant={engine.paused ? 'ok' : 'default'} onClick={() => void invoke('engine/togglePause')}>
            {engine.paused ? <PlayCircle size={14} /> : <PauseCircle size={14} />}<span>{engine.paused ? '启用映射' : '暂停映射'}</span>
          </Button>
          <Button size="xs" className="caption-operation" aria-label="紧急停止" variant="danger" onClick={() => void invoke('engine/emergencyStop')}
            title="停止运行、释放输入并暂停映射"><Square size={12} /><span>紧急停止</span></Button>
        </div>
        <div className="caption-window" data-no-drag="true">
          <button type="button" onClick={() => void invoke('window/minimize')} title="最小化" aria-label="最小化"><Minus size={14} /></button>
          <button type="button" onClick={() => void invoke('window/toggleMaximize')}
            title={windowState.maximized ? '向下还原' : '最大化'} aria-label={windowState.maximized ? '向下还原' : '最大化'}>
            {windowState.maximized ? <Copy size={12} /> : <Square size={12} />}
          </button>
          <button type="button" onClick={() => void invoke('window/close', { macroDirty })}
            title="关闭（收起至托盘）" aria-label="关闭"><X size={15} /></button>
        </div>
      </header>
      <div className="workspace-bar">
        <nav className="caption-nav" aria-label="主导航">
          <LayoutGroup id="workspace-nav">
            {navItems.map(({ id, label, icon: Icon }) => (
              <button key={id} type="button" data-nav-tab={id} aria-label={label} title={label} aria-current={activeTab === id ? 'page' : undefined}
                onPointerEnter={() => preload(id)} onFocus={() => preload(id)}
                onClick={(event) => setActiveTab(id, event.detail > 0)}>
                {activeTab === id && <m.span aria-hidden="true" className="caption-nav-indicator" layoutId="indicator" layoutDependency={activeTab}
                  transition={{ layout: { duration: animateEntry ? .19 : 0, ease: easeOut } }} />}
                <Icon size={15} aria-hidden="true" /><span className="caption-nav-label">{label}</span>
              </button>
            ))}
          </LayoutGroup>
        </nav>
        <div className="caption-device" data-connected={device.connected} title={device.statusText}>
          {device.connected ? <i className="state-led" /> : <Wifi size={13} />}
          <span>{device.statusText}</span>
          {percent !== null && <span className="caption-battery font-mono-num" data-low={percent <= 15}>
            <Battery size={13} aria-hidden="true" />{percent}%
          </span>}
        </div>
      </div>

      <main className="desktop-workspace" data-active-page={activeTab}>
        {workspace('home', <HomePage snapshot={snapshot} onNavigate={setActiveTab}
          productColor={productColor} onProductColorChange={changeProductColor}
          onRefresh={() => invoke('device/refresh')}
          onOpenBinding={(slot, byPointer) => { setSelectedSlot(slot); setActiveTab('buttons', byPointer) }} />)}
        {workspace('macro',
          <MacroStudioPage macros={macros} profiles={profiles} engine={engine} selectedMacroName={selectedMacroName}
            folders={snapshot.macroFolders} history={snapshot.importHistory} revision={snapshot.libraryRevision}
            onSelectMacroName={setSelectedMacroName} selectedSlot={selectedSlot} onSelectSlot={setSelectedSlot}
            onNotify={notify} onDirtyChange={setMacroDirty} macroRequest={macroRequest} />)}
        {workspace('buttons', <KeyBindingsPage macros={macros} profiles={profiles} engine={engine} device={device}
          productColor={productColor} onProductColorChange={changeProductColor}
          selectedSlot={selectedSlot} physicalSlot={physicalSlot} onSelectSlot={setSelectedSlot} onNotify={notify} />)}
        {workspace('performance', <PerformancePage device={device} motion={motion} onNotify={notify} />)}
        {workspace('profiles', <ProfilesPage profiles={profiles} macros={macros} engine={engine} device={device} onNotify={notify} />)}
        {workspace('diagnostics', <DiagnosticsPage appVersion={snapshot.appVersion} buildChannel={snapshot.buildChannel}
          engine={engine} device={device} logs={diagnostics} onNotify={notify} />)}
      </main>

      <footer className="desktop-status">
        <div className="status-engine" aria-live="polite">
          <i className="state-led" data-state={!engine.ready ? 'danger' : engine.paused ? 'warn' : engine.runningName ? 'running' : 'ok'} />
          <strong>{!engine.ready ? '输入引擎未就绪' : engine.paused ? '映射已暂停 · 实体输入直通' : '映射已启用'}</strong>
          {engine.runningName && <span className="truncate" title={engine.runningName}>运行 {engine.runningName}</span>}
          {engine.releasePending && <span className="status-warning">等待释放残余输入</span>}
          {engine.pauseReason && <span className="status-warning truncate" title={engine.pauseReason}>{engine.pauseReason}</span>}
        </div>
        <div className="status-device">
          {dpi !== null && <span className="font-mono-num status-performance">{dpi} DPI{hz !== null ? ` · ${hz} Hz` : ''}</span>}
          <button type="button" onClick={(event) => setActiveTab('profiles', event.detail > 0)} className="status-profile" title={engine.activeProfileName}>
            生效方案 <strong>{engine.activeProfileName}</strong>{engine.matchApp && <span> · 自动</span>}
          </button>
          <kbd className="status-hotkey" title="全局热键">{engine.hotkeyText}</kbd>
        </div>
      </footer>

      <div className="desktop-notice">
        <span className="sr-only" role="status">{toast && !toast.isError && <span key={toast.id}>{toast.text}</span>}</span>
        <span className="sr-only" role="alert">{toast?.isError && <span key={toast.id}>{toast.text}</span>}</span>
        {toast && <div key={toast.id} data-error={toast.isError}>
          {toast.isError ? <CircleAlert size={16} /> : <Check size={16} />}
          <span aria-hidden="true">{toast.text}</span>
          <button className="caption-tool" type="button" aria-label="关闭通知" onClick={() => setToast(null)}><X size={14} /></button>
        </div>}
      </div>
      <PreferencesDialog open={preferencesOpen} onOpenChange={setPreferencesOpen} appVersion={snapshot.appVersion}
        appearance={appearance} onAppearance={changeAppearance} color={productColor} onColor={changeProductColor}
        motion={motionPreference} onMotion={onMotionPreferenceChange} onCloseAutoFocus={(event) => {
          event.preventDefault()
          preferencesButton.current?.focus()
        }} />
      {commandLoaded && <Suspense fallback={null}><CommandPalette groups={commandGroups} open={commandOpen} onOpenChange={setCommandOpen}
        onCloseAutoFocus={(event) => {
          event.preventDefault()
          if (document.querySelector('.preferences-dialog[data-state="open"]')) return
          const previous = commandReturnFocus.current
          if (previous?.getClientRects().length && previous !== document.body) previous.focus()
          else commandButton.current?.focus()
        }} />
      </Suspense>}
    </div>
  )
}
