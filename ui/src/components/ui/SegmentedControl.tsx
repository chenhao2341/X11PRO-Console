import { useId, useState } from 'react'
import type { LucideIcon } from 'lucide-react'
import * as ToggleGroup from '@radix-ui/react-toggle-group'
import { LayoutGroup } from 'motion/react'
import * as m from 'motion/react-m'
import { useInterfaceMotion } from '../../lib/interfaceMotion'

export function SegmentedControl<T extends string>({ label, value, options, onValueChange }: {
  label: string
  value: T | ''
  options: readonly { value: T; label: string; icon: LucideIcon }[]
  onValueChange: (value: T) => void
}) {
  const motionEnabled = useInterfaceMotion()
  const groupId = useId()
  const [pointer, setPointer] = useState(false)

  return (
    <LayoutGroup id={groupId}>
      <ToggleGroup.Root type="single" aria-label={label} value={value} className="editor-views"
        onValueChange={(selected) => {
          const option = options.find((option) => option.value === selected)
          if (option) onValueChange(option.value)
        }}>
        {options.map(({ value: id, label, icon: Icon }) => (
          <ToggleGroup.Item key={id} value={id} onClick={(event) => setPointer(event.detail > 0)}>
            {id === value && <m.span aria-hidden="true" className="segmented-indicator" layoutId="selected-segment"
              transition={{ layout: { duration: pointer && motionEnabled ? .15 : 0, ease: [.23, 1, .32, 1] } }} />}
            <Icon size={14} aria-hidden="true" />{label}
          </ToggleGroup.Item>
        ))}
      </ToggleGroup.Root>
    </LayoutGroup>
  )
}
