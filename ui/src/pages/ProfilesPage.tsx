import { useEffect, useMemo, useRef, useState } from 'react'
import {
  Check,
  Download,
  FolderOpen,
  HardDrive,
  Plus,
  RotateCcw,
  Save,
  Upload,
} from 'lucide-react'
import { callBackend } from '../lib/bridge'
import type { DeviceReadingDto, EngineStateDto, MacroDto, ProfileDto } from '../types/driver'
import { Button, ModalDialog, ObsidianInput, SwitchToggle } from '../components/ui/Controls'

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

  const selectedProfile = useMemo(
    () => profiles.find((p) => p.name === engine.selectedProfileName) ?? profiles[0],
    [profiles, engine.selectedProfileName],
  )

  const draftSource = useRef('')
  const application = selectedProfile?.application ?? ''
  const profileKey = JSON.stringify([selectedProfile?.name, application])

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
    try {
      await callBackend('profile/copy', { name: newProfileName })
      setCopyModalOpen(false)
      setNewProfileName('')
      onNotify('已创建并切换到新方案')
    } catch (err) {
      onNotify((err as Error).message, true)
    }
  }

  const resetProfile = async () => {
    try {
      await callBackend('profile/reset', { name: selectedProfile?.name })
      onNotify(`已清空方案「${selectedProfile?.name}」的按键绑定`)
    } catch (err) {
      onNotify((err as Error).message, true)
    }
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
    try {
      await callBackend('profile/saveAppExe', {
        profileName: selectedProfile?.name,
        exePath: exeInput,
      })
      onNotify(exeInput.trim() ? '已保存前台应用自动切换路径' : '已解除方案应用关联')
    } catch (err) {
      onNotify((err as Error).message, true)
    }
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
    <div className="profiles-workspace grid grid-cols-[1.05fr_1fr] h-full min-h-0 bg-[var(--bg-canvas)]">
      {/* Left: Profile Cards Deck */}
      <div className="px-4 py-3.5 border-r border-[var(--hairline)] flex flex-col min-h-0">
        <div className="flex items-center justify-between mb-4 shrink-0">
          <div>
            <div className="text-[15.5px] font-bold text-[var(--ink-1)]">
              配置方案 <span className="font-mono-num text-[13px] font-normal text-[var(--ink-3)] ml-1">{profiles.length}/50</span>
            </div>
            <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">管理方案与应用匹配</div>
          </div>
          <Button
            size="sm"
            variant="primary"
            onClick={() => {
              setNewProfileName(`${selectedProfile?.name || '方案'} 副本`)
              setCopyModalOpen(true)
            }}
          >
            <Plus className="w-4 h-4" /> 复制方案
          </Button>
        </div>

        <div className="flex-1 overflow-y-auto pr-1 space-y-1.5">
          {profiles.map((p) => {
            const isEditing = p.name === engine.selectedProfileName
            const isLive = p.name === engine.activeProfileName
            return (
              <button
                type="button"
                key={p.name}
                aria-pressed={isEditing}
                onClick={() => void selectProfile(p.name)}
                className={`profile-row border cursor-pointer transition-colors shadow-[inset_0_1px_0_var(--surface-sheen)] ${
                  isEditing
                    ? 'bg-[var(--accent-soft)] border-[var(--accent)]/70'
                    : 'bg-[var(--bg-rail)] border-[var(--hairline)] hover:border-[var(--hairline-strong)]'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <div className="flex items-center gap-2 min-w-0">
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

                <div className="mt-3 grid grid-cols-3 gap-2 text-[12px] text-[var(--ink-2)]">
                  <div className="px-2.5 py-1.5 rounded-md bg-[var(--bg-input)] border border-[var(--hairline)] truncate">
                    中：{slotLabel(p, 0)}
                  </div>
                  <div className="px-2.5 py-1.5 rounded-md bg-[var(--bg-input)] border border-[var(--hairline)] truncate">
                    后：{slotLabel(p, 1)}
                  </div>
                  <div className="px-2.5 py-1.5 rounded-md bg-[var(--bg-input)] border border-[var(--hairline)] truncate">
                    前：{slotLabel(p, 2)}
                  </div>
                </div>
                {p.application && (
                  <div className="mt-2 text-[12px] font-mono-num text-[var(--ink-3)] truncate" title={p.application}>
                    关联程序：{p.application}
                  </div>
                )}
              </button>
            )
          })}
        </div>
      </div>

      {/* Right: Auto App Switch, Backup & Onboard Storage Check */}
      <div className="px-4 py-3.5 flex flex-col gap-6 overflow-y-auto bg-[var(--bg-chrome)]/40">
        <div className="space-y-3.5 pb-5 border-b border-[var(--hairline)]">
          <div className="flex items-center justify-between gap-4">
            <div>
              <div className="text-[15px] font-bold text-[var(--ink-1)]">前台应用自动切换</div>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
                当指定游戏或程序位于前台窗口时自动激活对应鼠标方案
              </div>
            </div>
            <SwitchToggle
              checked={engine.matchApp}
              onCheckedChange={(checked) => {
                void callBackend('profile/setMatchApp', { matchApp: checked })
                  .then(() => onNotify(checked ? '已开启按前台应用自动切换' : '已关闭自动切换（固定使用手动方案）'))
                  .catch((err: Error) => onNotify(err.message, true))
              }}
            />
          </div>

          <div className="space-y-2 pt-1">
            <label className="block text-[12.5px] text-[var(--ink-2)]">
              为方案「<b className="text-[var(--ink-1)]">{selectedProfile?.name}</b>」指定关联程序 (.exe)
            </label>
            <ObsidianInput
              type="text"
              value={exeInput}
              onChange={(e) => setExeInput(e.target.value)}
              placeholder="例如：C:\Games\Apex\r5apex.exe（留空表示全局默认兜底方案）"
              className="w-full h-9 font-mono-num text-[12.5px]"
            />
            <div className="flex items-center justify-between gap-2 pt-1">
              <Button size="sm" variant="danger" onClick={() => void resetProfile()}>
                <RotateCcw className="w-3.5 h-3.5" /> 清空当前按键映射
              </Button>
              <div className="flex items-center gap-2">
                <Button size="sm" onClick={() => void pickExe()}>
                  <FolderOpen className="w-3.5 h-3.5" /> 浏览程序
                </Button>
                <Button size="sm" variant="primary" onClick={() => void saveExe()}>
                  <Save className="w-3.5 h-3.5" /> 保存关联
                </Button>
              </div>
            </div>
          </div>
        </div>

        <div className="space-y-3 pb-5 border-b border-[var(--hairline)]">
          <div>
            <div className="text-[15px] font-bold text-[var(--ink-1)]">配置导出与本地备份</div>
            <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">
              当前本地已存储 <b className="text-[var(--ink-1)] font-mono-num">{macros.length}</b> 条宏与{' '}
              <b className="text-[var(--ink-1)] font-mono-num">{profiles.length}</b> 套方案
            </div>
          </div>
          <div className="grid grid-cols-2 gap-3">
            <Button size="md" onClick={() => void exportXml()}>
              <Download className="w-4 h-4 text-[var(--accent)]" /> 导出配置 XML
            </Button>
            <Button size="md" onClick={() => void importXml()}>
              <Upload className="w-4 h-4" /> 导入并迁移配置
            </Button>
          </div>
        </div>

        <div className="space-y-3">
          <div className="flex items-center justify-between gap-3">
            <div>
              <div className="text-[15px] font-bold text-[var(--ink-1)] flex items-center gap-2">
                <HardDrive className="w-4 h-4 text-[var(--accent)]" /> 鼠标板载按键核对
              </div>
              <div className="text-[12.5px] text-[var(--ink-2)] mt-0.5">核对无线接收器连接下的板载默认按键响应</div>
            </div>
            <Button size="sm" disabled={device.busy} onClick={() => void callBackend('device/checkOnboard').catch((err: Error) => onNotify(err.message, true))}>
              检测板载按键
            </Button>
          </div>
          <div className="p-3 rounded-lg bg-[var(--bg-rail)] border border-[var(--hairline)] shadow-[inset_0_1px_0_var(--surface-sheen)] text-[12.5px] text-[var(--ink-1)]">
            {device.onboardStatus}
          </div>
        </div>
      </div>

      <ModalDialog
        open={copyModalOpen}
        onOpenChange={setCopyModalOpen}
        title="复制配置方案"
        description={`将基于「${selectedProfile?.name}」的按键分配创建独立方案`}
        maxWidthClass="max-w-sm"
      >
        <div className="space-y-3">
          <ObsidianInput
            type="text"
            maxLength={40}
            value={newProfileName}
            autoFocus
            onChange={(e) => setNewProfileName(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') void copyProfile()
            }}
            placeholder="输入新方案名称（1–40 字符）"
            className="w-full h-9"
          />
          <div className="flex justify-end gap-2">
            <Button onClick={() => setCopyModalOpen(false)}>取消</Button>
            <Button variant="primary" onClick={() => void copyProfile()}>创建方案</Button>
          </div>
        </div>
      </ModalDialog>
    </div>
  )
}
