import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import { Check, Contrast } from 'lucide-react'
import { appearances, isAppearance, type Appearance } from '../lib/appearance'

export function AppearanceMenu({ appearance, onChange }: {
  appearance: Appearance
  onChange: (appearance: Appearance) => void
}) {
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <button type="button" className="caption-tool appearance-trigger" aria-label="切换外观" title="切换外观">
          <Contrast size={16} aria-hidden="true" />
        </button>
      </DropdownMenu.Trigger>
      <DropdownMenu.Portal>
        <DropdownMenu.Content className="appearance-menu" align="end" sideOffset={8} collisionPadding={8}>
          <DropdownMenu.Label className="appearance-menu-label">外观</DropdownMenu.Label>
          <DropdownMenu.RadioGroup value={appearance} onValueChange={(value) => isAppearance(value) && onChange(value)}>
            {appearances.map(({ id, label }) => (
              <DropdownMenu.RadioItem key={id} value={id} data-theme-option={id} className="appearance-menu-item">
                <span className="appearance-swatch" data-swatch={id} aria-hidden="true"><span /></span>
                <span>{label}</span>
                <DropdownMenu.ItemIndicator className="appearance-indicator"><Check size={15} /></DropdownMenu.ItemIndicator>
              </DropdownMenu.RadioItem>
            ))}
          </DropdownMenu.RadioGroup>
        </DropdownMenu.Content>
      </DropdownMenu.Portal>
    </DropdownMenu.Root>
  )
}
