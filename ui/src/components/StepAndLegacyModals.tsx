import React, { useEffect, useState } from 'react'
import { Keyboard } from 'lucide-react'
import { callBackend } from '../lib/bridge'
import { Button, ModalDialog, ObsidianInput, RadixSelect } from './ui/Controls'

const STEP_KINDS = [
  { value: '按键', label: '按键（按下并松开组合键）' },
  { value: '按下', label: '按下（保持单键按下）' },
  { value: '松开', label: '松开（释放单个键）' },
  { value: '点击', label: '鼠标点击（左/右/中键）' },
  { value: '鼠标按下', label: '鼠标按下（左/右/中键）' },
  { value: '鼠标松开', label: '鼠标松开（左/右/中键）' },
  { value: '移动', label: '相对移动 XY' },
  { value: '等待', label: '等待延迟（毫秒）' },
]

export function StepEditorModal({
  open,
  onOpenChange,
  initialLine,
  shortcutOnly = false,
  onConfirm,
}: {
  open: boolean
  onOpenChange: (v: boolean) => void
  initialLine: string
  shortcutOnly?: boolean
  onConfirm: (normalizedLine: string) => Promise<void> | void
}) {
  const [kind, setKind] = useState('按键')
  const [value, setValue] = useState('A')
  const [capturingKey, setCapturingKey] = useState(false)
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!open) return
    setError('')
    const trimmed = initialLine.trim()
    const match = /^(\S+)\s*(.*)$/.exec(trimmed)
    if (shortcutOnly) {
      setKind('按键')
      setValue(match ? match[2].trim() || match[1] : '')
      setCapturingKey(true)
    } else if (match) {
      setKind(STEP_KINDS.some((s) => s.value === match[1]) ? match[1] : '按键')
      setValue(match[2].trim())
      setCapturingKey(false)
    } else {
      setKind('按键')
      setValue('A')
      setCapturingKey(false)
    }
  }, [open, initialLine, shortcutOnly])

  const handleKeyCapture = async (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (!capturingKey) return
    e.preventDefault()
    e.stopPropagation()
    const vk = e.keyCode
    if (kind === '按键' && (vk === 16 || vk === 17 || vk === 18)) return
    try {
      const res = await callBackend<{ keyName: string }>('macro/resolveKey', { vk })
      const mods: string[] = []
      if (e.ctrlKey) mods.push('Ctrl')
      if (e.shiftKey) mods.push('Shift')
      if (e.altKey) mods.push('Alt')
      if (kind === '按键') {
        setValue([...mods, res.keyName].join('+'))
      } else {
        setValue(res.keyName)
      }
      setCapturingKey(false)
      setError('')
    } catch (err) {
      setError((err as Error).message)
    }
  }

  const submit = async () => {
    setError('')
    setSaving(true)
    try {
      const candidate = `${kind} ${value.trim()}`
      const res = await callBackend<{ normalized: string }>('macro/validateStep', { line: candidate })
      await onConfirm(shortcutOnly ? res.normalized.replace(/^按键\s+/, '') : res.normalized)
      onOpenChange(false)
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setSaving(false)
    }
  }

  const hintText =
    kind === '移动'
      ? '输入水平与垂直相对偏移整数（-65535 至 65535），例如：0 12'
      : kind === '等待'
        ? '输入延迟毫秒数（1–65535 ms），例如：50'
        : kind === '点击' || kind.startsWith('鼠标')
          ? '选择：左键、右键 或 中键'
          : kind === '按键'
            ? '支持最多 5 键组合，如 Ctrl+Shift+K 或 A（可点「捕捉按键」直接按）'
            : '按下 / 松开需填单个键名，如 Shift 或 A'

  return (
    <ModalDialog
      open={open}
      onOpenChange={onOpenChange}
      title={shortcutOnly ? '绑定按键快捷键' : '编辑宏动作步骤'}
      description={shortcutOnly ? '将选中的鼠标中键或侧键直接映射为单个/组合快捷键' : '步骤指令将交由输入引擎严格校验'}
      maxWidthClass="max-w-md"
    >
      <div className="flex flex-col gap-3.5">
        {!shortcutOnly && (
          <div>
            <label className="block text-[12px] text-[var(--ink-2)] mb-1.5">动作类型</label>
            <RadixSelect
              value={kind}
              onValueChange={(next) => {
                setKind(next)
                setCapturingKey(false)
                if (next === '等待' && !/^\d+$/.test(value)) setValue('50')
                else if ((next === '点击' || next.startsWith('鼠标')) && !['左键', '右键', '中键'].includes(value)) setValue('左键')
                else if (next === '移动' && !/^-?\d+\s+-?\d+$/.test(value)) setValue('0 10')
              }}
              options={STEP_KINDS}
              className="w-full"
            />
          </div>
        )}

        <div>
          <label className="block text-[12px] text-[var(--ink-2)] mb-1.5">
            {kind === '等待' ? '延迟时长 (ms)' : kind === '移动' ? '相对偏移 (X Y)' : '按键或鼠标参数'}
          </label>

          {kind === '点击' || kind === '鼠标按下' || kind === '鼠标松开' ? (
            <div className="grid grid-cols-3 gap-2">
              {['左键', '右键', '中键'].map((m) => (
                <button
                  key={m}
                  type="button"
                  onClick={() => setValue(m)}
                  className={`h-9 rounded-lg border text-[13px] font-medium cursor-pointer transition-colors ${
                    value === m
                      ? 'bg-[var(--accent-soft)] border-[var(--accent)] text-[var(--accent-hi)] font-semibold'
                      : 'bg-[var(--bg-input)] border-[var(--hairline-strong)] text-[var(--ink-2)] hover:text-[var(--ink-1)]'
                  }`}
                >
                  {m}
                </button>
              ))}
            </div>
          ) : (
            <div className="flex gap-2">
              <ObsidianInput
                type="text"
                value={value}
                autoFocus
                onChange={(e) => setValue(e.target.value)}
                onKeyDown={handleKeyCapture}
                placeholder={capturingKey ? '请直接按下键盘按键或组合键…' : ''}
                className={`flex-1 font-mono-num ${
                  capturingKey ? 'border-[var(--warn)] ring-1 ring-[var(--warn)]/40' : ''
                }`}
              />
              {(kind === '按键' || kind === '按下' || kind === '松开') && (
                <Button
                  type="button"
                  variant={capturingKey ? 'warn' : 'default'}
                  onClick={() => setCapturingKey((v) => !v)}
                >
                  <Keyboard className="w-3.5 h-3.5" />
                  {capturingKey ? '捕捉中…' : '捕捉按键'}
                </Button>
              )}
            </div>
          )}
          <p className="text-[12px] text-[var(--ink-3)] mt-1.5">{hintText}</p>
        </div>

        {error && (
          <div className="px-3 py-2 rounded-lg bg-[var(--danger)]/14 border border-[var(--danger)]/40 text-[var(--danger)] text-[12.5px]">
            {error}
          </div>
        )}

        <div className="flex justify-end gap-2 mt-1">
          <Button type="button" onClick={() => onOpenChange(false)}>取消</Button>
          <Button type="button" variant="primary" disabled={saving} onClick={submit}>
            {saving ? '校验中…' : shortcutOnly ? '保存绑定' : '确认步骤'}
          </Button>
        </div>
      </div>
    </ModalDialog>
  )
}
