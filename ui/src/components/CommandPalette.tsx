import type { ComponentProps } from 'react'
import { Command } from 'cmdk'
import { Check, Search, type LucideIcon } from 'lucide-react'
import { ModalDialog } from './ui/Controls'

type PaletteAction = {
  id: string
  label: string
  icon?: LucideIcon
  keywords?: string[]
  current?: boolean
  run: () => void
}

export type CommandGroup = { title: string; actions: PaletteAction[] }

export default function CommandPalette({ groups, open, onOpenChange, onCloseAutoFocus }: {
  groups: CommandGroup[]
} & Pick<ComponentProps<typeof ModalDialog>, 'open' | 'onOpenChange' | 'onCloseAutoFocus'>) {
  return <ModalDialog open={open} onOpenChange={onOpenChange} onCloseAutoFocus={onCloseAutoFocus}
    title="命令面板" panelClass="command-dialog" maxWidthClass="max-w-lg">
    <Command label="工作台命令" className="desktop-command">
      <div className="command-input"><Search size={16} aria-hidden="true" /><Command.Input autoFocus placeholder="查找命令或宏" /></div>
      <Command.List>
        <Command.Empty>没有匹配项</Command.Empty>
        {groups.filter(({ actions }) => actions.length).map(({ title, actions }) =>
          <Command.Group key={title} heading={title}>
            {actions.map(({ id, label, icon: Icon, keywords, current, run }) =>
              <Command.Item key={id} value={id} keywords={[label, ...(keywords ?? [])]} onSelect={() => { onOpenChange(false); run() }}>
                {Icon && <Icon size={14} aria-hidden="true" />}<span className="truncate">{label}</span>
                {current && <span className="command-current"><Check size={12} aria-hidden="true" />当前</span>}
              </Command.Item>
            )}
          </Command.Group>
        )}
      </Command.List>
      <div className="command-hints"><span><kbd>↑</kbd> <kbd>↓</kbd> 选择</span><span><kbd>Enter</kbd> 打开</span><span><kbd>Esc</kbd> 关闭</span></div>
    </Command>
  </ModalDialog>
}
