import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Check,
  Download,
  FolderOpen,
  HardDrive,
  Plus,
  RotateCcw,
  Save,
  Search,
  Upload,
} from 'lucide-react'
import { callBackend } from '../lib/bridge'
import type { DeviceReadingDto, EngineStateDto, MacroDto, ProfileDto } from '../types/driver'
import { Button, ModalDialog, ObsidianInput, SwitchToggle } from '../components/ui/Controls'
import './profiles.css'

export function ProfilesPage({
  profiles,
  macros,
  engine,
  device,
  onNotify,
}: {
  profiles: ProfileDto[]
  macros: MacroDto[]
  engine: EngineStateDto
  device: DeviceReadingDto
  onNotify: (msg: string, isError?: boolean) => void
}) {
  const [exeInput, setExeInput] = useState('')
  const [copyModalOpen, setCopyModalOpen] = useState(false)
  const [newProfileName, setNewProfileName] = useState('')
  const [query, setQuery] = useState('')
  const [resetTarget, setResetTarget] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const copyButton = useRef<HTMLButtonElement>(null)
  const resetButton = useRef<HTMLButtonElement>(null)

  const selectedProfile = useMemo(
    () => profiles.find((p) => p.name === engine.selectedProfileName) ?? profiles[0],
    [profiles, engine.selectedProfileName],
  )

  const draftSource = useRef('')
  const application = selectedProfile?.application ?? ''
  const profileKey = JSON.stringify([selectedProfile?.name, application])
  const visibleProfiles = useMemo(() => {
    const keyword = query.trim().toLocaleLowerCase('zh-CN')
    return keyword ? profiles.filter((profile) =>
      [profile.name, profile.application].some((text) => text?.toLocaleLowerCase('zh-CN').includes(keyword))) : profiles
  }, [profiles, query])

  useEffect(() => {
    if (draftSource.current === profileKey) return
    draftSource.current = profileKey
    setExeInput(application)
  }, [profileKey, application])

  const selectProfile = async (name: string) => {
    try {
      await callBackend('profile/select', { name })
      onNotify(`已切换编辑方案：${name}`)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const copyProfile = async () => {
    if (busy || !newProfileName.trim()) return
    setBusy(true)
    try {
      await callBackend('profile/copy', { name: newProfileName })
      setCopyModalOpen(false)
      setNewProfileName('')
      setQuery('')
      onNotify('已创建并切换到新方案')
    } catch (err) {
      onNotify((err as Error).message, true)
    } finally { setBusy(false) }
  }

  const resetProfile = async () => {
    if (busy || !resetTarget) return
    setBusy(true)
    try {
      await callBackend('profile/reset', { name: resetTarget })
      setResetTarget(null)
      onNotify(`已清空方案「${resetTarget}」的按键绑定`)
    } catch (err) {
      onNotify((err as Error).message, true)
    } finally { setBusy(false) }
  }

  const pickExe = async () => {
    try {
      const res = await callBackend<{ path: string | null }>('profile/pickAppExe')
      if (res.path) setExeInput(res.path)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const saveExe = async () => {
    if (busy || !selectedProfile || exeInput.trim() === application) return
    setBusy(true)
    try {
      await callBackend('profile/saveAppExe', {
        profileName: selectedProfile?.name,
        exePath: exeInput,
      })
      onNotify(exeInput.trim() ? '已保存前台应用自动切换路径' : '已解除方案应用关联')
    } catch (err) {
      onNotify((err as Error).message, true)
    } finally { setBusy(false) }
  }

  const exportXml = async () => {
    try {
      const res = await callBackend<{ path: string | null }>('config/exportXml')
      if (res.path) onNotify(`配置与宏库已导出至：${res.path}`)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const importXml = async () => {
    try {
      const res = await callBackend<{ imported: boolean }>('config/importXml')
      if (res.imported) onNotify('已从 XML 文件导入配置与宏库')
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const slotLabel = (p: ProfileDto, slot: number) =>
    p.shortcuts[slot] ? `快捷键: ${p.shortcuts[slot]}` : p.bindings[slot] || '原功能'

  return (
    <div className="profiles-workspace">
      <section className="profile-library" aria-labelledby="profile-library-title">
        <header className="profile-section-heading">
          <div>
            <h1 id="profile-library-title">配置方案</h1>
            <p><span className="font-mono-num">{profiles.length} / 50</span> 套方案</p>
          </div>
          <Button
            ref={copyButton}
            size="sm"
            variant="primary"
            disabled={!selectedProfile}
            onClick={() => {
              setNewProfileName(`${selectedProfile?.name || '方案'} 副本`)
              setCopyModalOpen(true)
            }}
          >
            <Plus className="w-4 h-4" /> 复制方案
          </Button>
        </header>
        <label className="profile-search">
          <Search size={15} aria-hidden="true" />
          <ObsidianInput type="search" value={query} onChange={(event) => setQuery(event.target.value)}
            aria-label="搜索配置方案" placeholder="查找方案名称或关联程序" />
        </label>

        <div className="profile-deck">
          {visibleProfiles.length === 0 && <p className="workbench-empty">没有匹配的方案</p>}
          {visibleProfiles.map((p) => {
            const isEditing = p.name === engine.selectedProfileName
            const isLive = p.name === engine.activeProfileName
            return (
              <button
                type="button"
                key={p.name}
                aria-pressed={isEditing}
                onClick={() => void selectProfile(p.name)}
                className="profile-row"
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="profile-card-header">
                    <span className="font-bold text-[14.5px] text-[var(--ink-1)] truncate">{p.name}</span>
                    {isEditing && (
                      <span className="px-2 py-0.5 rounded text-[11px] bg-[var(--accent)]/18 text-[var(--accent-hi)] font-semibold">
                        正在编辑
                      </span>
                    )}
                    {isLive && (
                      <span className="px-2 py-0.5 rounded text-[11px] bg-[var(--ok)]/16 text-[var(--ok)] font-semibold">
                        当前生效
                      </span>
                    )}
                  </div>
                  {isEditing && <Check className="w-4 h-4 text-[var(--accent)] shrink-0" />}
                </div>

                <dl className="profile-card-bindings">
                  {['中键', '后退', '前进'].map((label, slot) => (
                    <div key={label}><dt>{label}</dt><dd title={slotLabel(p, slot)}>{slotLabel(p, slot)}</dd></div>
                  ))}
                </dl>
                {p.application && (
                  <div className="mt-2 text-[12px] font-mono-num text-[var(--ink-3)] truncate" title={p.application}>
                    关联程序：{p.application}
                  </div>
                )}
              </button>
            )
          })}
        </div>
      </section>

      <div className="profile-settings">
        <section className="profile-panel" aria-labelledby="profile-app-title">
          <div className="flex items-center justify-between gap-4">
            <div>
              <h2 id="profile-app-title">前台应用自动切换</h2>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
                指定程序位于前台时启用对应方案
              </div>
            </div>
            <SwitchToggle
              label="前台应用自动切换"
              checked={engine.matchApp}
              onCheckedChange={(checked) => {
                void callBackend('profile/setMatchApp', { matchApp: checked })
                  .then(() => onNotify(checked ? '已开启按前台应用自动切换' : '已关闭自动切换（固定使用手动方案）'))
                  .catch((err: Error) => onNotify(err.message, true))
              }}
            />
          </div>

          <div className="space-y-2 pt-1">
            <label className="block text-[12.5px] text-[var(--ink-2)]" htmlFor="profile-app-exe">
              为方案「<b className="text-[var(--ink-1)]">{selectedProfile?.name}</b>」指定关联程序 (.exe)
            </label>
            <ObsidianInput
              id="profile-app-exe"
              type="text"
              value={exeInput}
              onChange={(e) => setExeInput(e.target.value)}
              placeholder="留空可解除应用关联"
              className="w-full h-9 font-mono-num text-[12.5px]"
            />
            <div className="profile-edit-actions">
              <span>{exeInput.trim() !== application ? '关联有待保存' : ''}</span>
              <div className="flex items-center gap-2">
                <Button size="sm" onClick={() => void pickExe()}>
                  <FolderOpen className="w-3.5 h-3.5" /> 浏览程序
                </Button>
                <Button size="sm" variant="primary" disabled={busy || !selectedProfile || exeInput.trim() === application} onClick={() => void saveExe()}>
                  <Save className="w-3.5 h-3.5" /> 保存关联
                </Button>
              </div>
            </div>
          </div>
          <div className="profile-reset-row">
            <Button ref={resetButton} size="xs" variant="ghost" disabled={busy || !selectedProfile ||
              ![...selectedProfile.shortcuts, ...selectedProfile.bindings].some(Boolean)} onClick={() => setResetTarget(selectedProfile?.name ?? null)}>
              <RotateCcw size={14} /> 清空当前按键映射
            </Button>
          </div>
        </section>

        <section className="profile-panel" aria-labelledby="profile-backup-title">
          <div>
            <h2 id="profile-backup-title">导入、导出与备份</h2>
            <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
              当前本地已存储 <b className="text-[var(--ink-1)] font-mono-num">{macros.length}</b> 条宏与{' '}
              <b className="text-[var(--ink-1)] font-mono-num">{profiles.length}</b> 套方案
            </div>
          </div>
          <div className="profile-backup-actions">
            <Button size="md" onClick={() => void exportXml()}>
              <Download className="w-4 h-4 text-[var(--accent)]" /> 导出配置 XML
            </Button>
            <Button size="md" onClick={() => void importXml()}>
              <Upload className="w-4 h-4" /> 导入并迁移配置
            </Button>
          </div>
        </section>

        <section className="profile-panel" aria-labelledby="profile-device-title">
          <div className="flex items-center justify-between gap-3">
            <div>
              <h2 id="profile-device-title">
                <HardDrive className="w-4 h-4 text-[var(--accent)]" /> 鼠标板载按键核对
              </h2>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">在已验证的 2.4G 固件上，两次读取并核对按键表。本机按键绑定与方案保存在 Windows。</div>
            </div>
            <Button size="sm" disabled={device.busy || !device.canCheckOnboard} onClick={() => void callBackend('device/checkOnboard').catch((err: Error) => onNotify(err.message, true))}>
              检测板载按键
            </Button>
          </div>
          <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)] text-[12.5px] text-[var(--ink-1)]">
            {device.canCheckOnboard ? device.onboardStatus : '请连接 2.4G 接收器并刷新。板载按键核对需要匹配已验证的固件回复。'}
            {device.canCheckOnboard && device.onboardSlots && <dl className="mt-2 grid grid-cols-2 gap-x-4 gap-y-1 text-[12px]">
              {device.onboardSlots.map((bytes, index) => <div key={index} className="flex justify-between gap-2">
                <dt className="text-[var(--ink-2)]">槽位 {index + 1}</dt><dd className="font-mono-num">{bytes}</dd>
              </div>)}
            </dl>}
          </div>
        </section>
      </div>

      <ModalDialog
        open={copyModalOpen}
        onOpenChange={(open) => { if (!busy) setCopyModalOpen(open) }}
        onCloseAutoFocus={(event) => { event.preventDefault(); copyButton.current?.focus() }}
        title="复制配置方案"
        description={`将基于「${selectedProfile?.name}」的按键分配创建独立方案`}
        maxWidthClass="max-w-sm"
      >
        <div className="space-y-3">
          <ObsidianInput
            aria-label="新方案名称"
            type="text"
            maxLength={40}
            value={newProfileName}
            autoFocus
            onChange={(e) => setNewProfileName(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !e.nativeEvent.isComposing) void copyProfile()
            }}
            placeholder="输入新方案名称（1–40 字符）"
            className="w-full h-9"
          />
          <div className="flex justify-end gap-2">
            <Button disabled={busy} onClick={() => setCopyModalOpen(false)}>取消</Button>
            <Button variant="primary" disabled={busy || !newProfileName.trim()} onClick={() => void copyProfile()}>创建方案</Button>
          </div>
        </div>
      </ModalDialog>
      <ModalDialog open={resetTarget !== null} onOpenChange={(open) => { if (!open && !busy) setResetTarget(null) }}
        onCloseAutoFocus={(event) => {
          event.preventDefault()
          if (resetButton.current?.disabled) copyButton.current?.focus()
          else resetButton.current?.focus()
        }}
        title="清空按键映射" description={`方案「${resetTarget ?? ''}」的三个可配置按键将恢复原功能，宏库会保留。`} maxWidthClass="max-w-sm">
        <div className="flex justify-end gap-2">
          <Button autoFocus disabled={busy} onClick={() => setResetTarget(null)}>取消</Button>
          <Button variant="danger" disabled={busy} onClick={() => void resetProfile()}>清空映射</Button>
        </div>
      </ModalDialog>
    </div>
  )
}
