import * as DropdownMenu from '@radix-ui/react-dropdown-menu'
import { Check, Contrast } from 'lucide-react'
import { appearances, isAppearance, type Appearance } from '../lib/appearance'
import { productColors, type ProductColor } from '../lib/productImages'
import './product-colors.css'

export function AppearanceMenu({ appearance, onChange, productColor, onProductColorChange }: {
  appearance: Appearance
  onChange: (appearance: Appearance) => void
  productColor: ProductColor
  onProductColorChange: (color: ProductColor) => void
}) {
  return (
    <DropdownMenu.Root>
      <DropdownMenu.Trigger asChild>
        <button type="button" className="caption-tool appearance-trigger" aria-label="切换外观" title="外观与配色">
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
          <DropdownMenu.Separator className="appearance-menu-divider" />
          <DropdownMenu.Label className="appearance-menu-label">鼠标外壳</DropdownMenu.Label>
          <DropdownMenu.RadioGroup value={productColor} onValueChange={(value) => {
            const option = productColors.find(({ id }) => id === value)
            if (option) onProductColorChange(option.id)
          }}>
            {productColors.map(({ id, label }) => (
              <DropdownMenu.RadioItem key={id} value={id} data-color={id} data-color-option={id} className="appearance-menu-item">
                <span className="product-swatch" aria-hidden="true" />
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
