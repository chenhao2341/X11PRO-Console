import * as ToggleGroup from '@radix-ui/react-toggle-group'
import { productColors, type ProductColor } from '../lib/productImages'
import './product-colors.css'

export function ProductColorPicker({ value, onChange }: {
  value: ProductColor
  onChange: (value: ProductColor) => void
}) {
  return <ToggleGroup.Root type="single" className="product-colors" aria-label="鼠标外壳配色"
    value={value} onValueChange={(next) => {
      const option = productColors.find(({ id }) => id === next)
      if (option) onChange(option.id)
    }}>
    {productColors.map(({ id, label }) => <ToggleGroup.Item key={id} value={id} data-color={id}>
      <span className="product-swatch" aria-hidden="true" />{label}
    </ToggleGroup.Item>)}
  </ToggleGroup.Root>
}
