import React from 'react'
import * as SelectPrimitive from '@radix-ui/react-select'
import * as SwitchPrimitive from '@radix-ui/react-switch'
import * as SliderPrimitive from '@radix-ui/react-slider'
import * as DialogPrimitive from '@radix-ui/react-dialog'
import * as TooltipPrimitive from '@radix-ui/react-tooltip'
import { Check, ChevronDown, X } from 'lucide-react'
import { clsx } from 'clsx'
import { twMerge } from 'tailwind-merge'

export function cn(...inputs: Array<string | undefined | false | null>) {
  return twMerge(clsx(inputs))
}

interface ButtonProps extends React.ComponentPropsWithRef<'button'> {
  variant?: 'default' | 'primary' | 'ok' | 'danger' | 'warn' | 'ghost'
  size?: 'xs' | 'sm' | 'md'
}

export function Button({ className, variant = 'default', size = 'sm', ...props }: ButtonProps) {
  const variants = {
    default:
      'bg-[var(--bg-control)] enabled:hover:bg-[var(--bg-hover)] enabled:active:bg-[var(--bg-active)] text-[var(--ink-1)] border border-[var(--hairline-strong)] shadow-[inset_0_1px_0_var(--surface-sheen)]',
    primary:
      'bg-[var(--accent)] enabled:hover:bg-[var(--accent-hi)] enabled:active:bg-[var(--accent-hi)] text-[var(--accent-ink)] font-semibold border border-[var(--accent-hi)]/80 shadow-[inset_0_1px_0_rgba(255,255,255,0.22)]',
    ok:
      'bg-[var(--ok)]/14 enabled:hover:bg-[var(--ok)]/22 text-[var(--ok)] border border-[var(--ok)]/42',
    danger:
      'bg-[var(--danger)]/14 enabled:hover:bg-[var(--danger)]/24 text-[var(--danger)] border border-[var(--danger)]/42',
    warn:
      'bg-[var(--warn)]/14 enabled:hover:bg-[var(--warn)]/24 text-[var(--warn)] border border-[var(--warn)]/45',
    ghost:
      'bg-transparent enabled:hover:bg-[var(--bg-hover)] enabled:active:bg-[var(--bg-active)] text-[var(--ink-2)] enabled:hover:text-[var(--ink-1)] border border-transparent',
  }
  const sizes = {
    xs: 'h-7 px-2.5 text-[12px] rounded-md gap-1.5',
    sm: 'h-8 px-3 text-[12.5px] rounded-lg gap-1.5',
    md: 'h-9 px-4 text-[13.5px] rounded-lg gap-2',
  }
  return (
    <button
      {...props}
      className={cn(
        'v3-control inline-flex items-center justify-center whitespace-nowrap font-medium duration-150 cursor-pointer disabled:opacity-38 disabled:cursor-not-allowed focus:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]/70',
        variants[variant],
        sizes[size],
        className,
      )}
    />
  )
}

export function ObsidianInput({
  className,
  ...props
}: React.InputHTMLAttributes<HTMLInputElement>) {
  return (
    <input
      {...props}
      className={cn(
        'v3-control h-8 px-3 rounded-lg bg-[var(--bg-input)] border border-[var(--hairline-strong)] text-[13px] text-[var(--ink-1)] placeholder:text-[var(--ink-3)] focus:outline-none focus:border-[var(--accent)] focus:ring-1 focus:ring-[var(--accent)]/35 transition-colors disabled:opacity-45 select-text',
        className,
      )}
    />
  )
}

export function RadixSelect({
  value,
  onValueChange,
  options,
  placeholder,
  label,
  disabled,
  className,
}: {
  value: string
  onValueChange: (v: string) => void
  options: Array<{ value: string; label: string }>
  placeholder?: string
  label?: string
  disabled?: boolean
  className?: string
}) {
  return (
    <SelectPrimitive.Root value={value} onValueChange={onValueChange} disabled={disabled}>
      <SelectPrimitive.Trigger
        aria-label={label}
        className={cn(
          'v3-control inline-flex items-center justify-between gap-2 h-8 px-3 rounded-lg bg-[var(--bg-control)] border border-[var(--hairline-strong)] text-[12.5px] text-[var(--ink-1)] hover:border-[var(--accent-ring)] focus:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]/70 disabled:opacity-40 cursor-pointer transition-colors',
          className,
        )}
      >
        <span className="min-w-0 truncate"><SelectPrimitive.Value placeholder={placeholder || '请选择'} /></span>
        <SelectPrimitive.Icon className="shrink-0">
          <ChevronDown className="w-3.5 h-3.5 text-[var(--ink-2)] shrink-0" />
        </SelectPrimitive.Icon>
      </SelectPrimitive.Trigger>
      <SelectPrimitive.Portal>
        <SelectPrimitive.Content
          position="popper"
          sideOffset={4}
          className="v3-menu z-50 min-w-[var(--radix-select-trigger-width)] max-h-64 overflow-y-auto rounded-lg bg-[var(--bg-popup)] border border-[var(--hairline-strong)] shadow-[var(--panel-shadow)] p-1 text-[var(--ink-1)]"
        >
          <SelectPrimitive.Viewport>
            {options.map((opt) => (
              <SelectPrimitive.Item
                key={opt.value}
                value={opt.value}
                className="relative flex items-center justify-between gap-3 px-2.5 py-2 rounded-md text-[12.5px] cursor-pointer outline-none data-[highlighted]:bg-[var(--accent-soft)] data-[highlighted]:text-[var(--ink-1)] data-[state=checked]:text-[var(--accent-hi)] data-[state=checked]:font-semibold"
              >
                <SelectPrimitive.ItemText>{opt.label}</SelectPrimitive.ItemText>
                <SelectPrimitive.ItemIndicator>
                  <Check className="w-3.5 h-3.5 text-[var(--accent)]" />
                </SelectPrimitive.ItemIndicator>
              </SelectPrimitive.Item>
            ))}
          </SelectPrimitive.Viewport>
        </SelectPrimitive.Content>
      </SelectPrimitive.Portal>
    </SelectPrimitive.Root>
  )
}

export function DpiSlider({
  value,
  label,
  min,
  max,
  step,
  color = 'var(--accent)',
  disabled,
  onValueChange,
}: {
  value: number
  label: string
  min: number
  max: number
  step: number
  color?: string
  disabled?: boolean
  onValueChange: (val: number) => void
}) {
  return (
    <SliderPrimitive.Root
      value={[value]}
      min={min}
      max={max}
      step={step}
      disabled={disabled}
      onValueChange={(vals) => onValueChange(vals[0] ?? value)}
      className="relative flex items-center select-none touch-none w-full h-6 cursor-pointer data-[disabled]:opacity-40 data-[disabled]:cursor-not-allowed"
    >
      <SliderPrimitive.Track className="relative grow rounded-full h-[5px] bg-[var(--bg-active)] border border-[var(--hairline)] overflow-hidden">
        <SliderPrimitive.Range
          className="absolute h-full rounded-full"
          style={{ backgroundColor: color }}
        />
      </SliderPrimitive.Track>
      <SliderPrimitive.Thumb
        aria-label={label}
        aria-valuetext={value.toLocaleString('zh-CN') + ' DPI'}
        className="block w-4 h-4 rounded-full bg-[var(--control-knob)] border-[2.5px] hover:scale-110 transition-transform focus:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent-ring)]"
        style={{ borderColor: color }}
      />
    </SliderPrimitive.Root>
  )
}

export function SwitchToggle({
  checked,
  onCheckedChange,
  disabled,
  label,
}: {
  checked: boolean
  onCheckedChange: (checked: boolean) => void
  disabled?: boolean
  label?: string
}) {
  return (
    <SwitchPrimitive.Root
      aria-label={label}
      checked={checked}
      onCheckedChange={onCheckedChange}
      disabled={disabled}
      className="w-10 h-5.5 rounded-full bg-[var(--bg-control)] border border-[var(--hairline-strong)] data-[state=checked]:bg-[var(--accent)] data-[state=checked]:border-[var(--accent)] transition-colors relative cursor-pointer disabled:opacity-40 shrink-0"
    >
      <SwitchPrimitive.Thumb className="block w-4 h-4 rounded-full bg-[var(--ink-3)] shadow transition-transform translate-x-0.5 data-[state=checked]:bg-[var(--accent-ink)] data-[state=checked]:translate-x-[19px]" />
    </SwitchPrimitive.Root>
  )
}

export function ObsidianTooltip({
  content,
  children,
}: {
  content: string
  children: React.ReactNode
}) {
  return (
    <TooltipPrimitive.Provider delayDuration={350}>
      <TooltipPrimitive.Root>
        <TooltipPrimitive.Trigger asChild>{children}</TooltipPrimitive.Trigger>
        <TooltipPrimitive.Portal>
          <TooltipPrimitive.Content
            sideOffset={6}
            className="z-50 px-2.5 py-1.5 rounded-md bg-[var(--bg-popup)] border border-[var(--hairline)] text-[12px] text-[var(--ink-1)] shadow-[var(--panel-shadow)] max-w-xs"
          >
            {content}
            <TooltipPrimitive.Arrow className="fill-[var(--bg-popup)]" />
          </TooltipPrimitive.Content>
        </TooltipPrimitive.Portal>
      </TooltipPrimitive.Root>
    </TooltipPrimitive.Provider>
  )
}

export function ModalDialog({
  open,
  onOpenChange,
  title,
  description,
  children,
  maxWidthClass = 'max-w-lg',
  panelClass,
  onCloseAutoFocus,
}: {
  open: boolean
  onOpenChange: (open: boolean) => void
  title: string
  description?: string
  children: React.ReactNode
  maxWidthClass?: string
  panelClass?: string
  onCloseAutoFocus?: React.ComponentProps<typeof DialogPrimitive.Content>['onCloseAutoFocus']
}) {
  return (
    <DialogPrimitive.Root open={open} onOpenChange={onOpenChange}>
      <DialogPrimitive.Portal>
        <DialogPrimitive.Overlay className="fixed inset-0 z-40 bg-[var(--dialog-scrim)]" />
        <DialogPrimitive.Content
          {...(!description && { 'aria-describedby': undefined })}
          onCloseAutoFocus={onCloseAutoFocus}
          className={cn(
            'dialog-panel fixed left-1/2 top-1/2 z-50 -translate-x-1/2 -translate-y-1/2 w-[92vw] bg-[var(--bg-popup)] border border-[var(--hairline-strong)] rounded-xl shadow-[var(--panel-shadow)] p-5 text-[var(--ink-1)] focus:outline-none',
            maxWidthClass,
            panelClass,
          )}
        >
          <header className="flex items-start justify-between gap-4 mb-4">
            <div>
              <DialogPrimitive.Title className="text-[15.5px] font-bold text-[var(--ink-1)]">
                {title}
              </DialogPrimitive.Title>
              {description && (
                <DialogPrimitive.Description className="text-[12.5px] text-[var(--ink-2)] mt-1">
                  {description}
                </DialogPrimitive.Description>
              )}
            </div>
            <DialogPrimitive.Close aria-label="关闭弹窗" className="p-1.5 rounded-lg text-[var(--ink-2)] hover:text-[var(--ink-1)] hover:bg-[var(--bg-hover)] cursor-pointer">
              <X className="w-4 h-4" />
            </DialogPrimitive.Close>
          </header>
          {children}
        </DialogPrimitive.Content>
      </DialogPrimitive.Portal>
    </DialogPrimitive.Root>
  )
}

export function NumberStepper({ value, min, max, step = 1, label, disabled = false, onChange }: {
  value: number; min: number; max: number; step?: number; label: string; disabled?: boolean; onChange: (value: number) => void
}) {
  const [text, setText] = React.useState(String(value))
  const [focused, setFocused] = React.useState(false)
  const cancelled = React.useRef(false)
  const beforeTyping = React.useRef(value)
  React.useEffect(() => { if (!focused) setText(String(value)) }, [value, focused])

  function update(next: number) {
    const normalized = Math.min(max, Math.max(min, min + Math.round((next - min) / step) * step))
    setText(String(normalized))
    if (normalized !== value) onChange(normalized)
  }

  function commit() {
    if (/^\d+$/.test(text.trim()) && Number.isSafeInteger(Number(text))) update(Number(text))
    else setText(String(value))
  }

  return <div className="num-stepper" onClick={(event) => event.stopPropagation()}>
    <button type="button" aria-label={'减少' + label} disabled={disabled || value <= min} onClick={() => update(value - step)}>−</button>
    <input aria-label={label} aria-valuemin={min} aria-valuemax={max} aria-valuenow={value} role="spinbutton"
      value={text} inputMode="numeric" disabled={disabled} onChange={(event) => {
        const raw = event.target.value
        setText(raw)
        const parsed = Number(raw.trim())
        if (/^\d+$/.test(raw.trim()) && parsed >= min && parsed <= max && (parsed - min) % step === 0 && parsed !== value) {
          onChange(parsed)
        }
      }}
      onFocus={() => { beforeTyping.current = value; cancelled.current = false; setFocused(true) }} onBlur={() => {
        if (!cancelled.current) commit()
        setFocused(false)
      }} onKeyDown={(event) => {
        switch (event.key) {
          case 'Enter': event.preventDefault(); event.currentTarget.blur(); break
          case 'Escape':
            event.preventDefault()
            cancelled.current = true
            if (beforeTyping.current !== value) onChange(beforeTyping.current)
            event.currentTarget.blur()
            break
          case 'ArrowUp': event.preventDefault(); update(value + step); break
          case 'ArrowDown': event.preventDefault(); update(value - step); break
        }
      }} />
    <button type="button" aria-label={'增加' + label} disabled={disabled || value >= max} onClick={() => update(value + step)}>+</button>
  </div>
}
