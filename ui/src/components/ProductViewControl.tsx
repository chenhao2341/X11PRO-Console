import { Layers, Scan } from 'lucide-react'
import type { ProductView } from '../lib/productImages'
import { SegmentedControl } from './ui/SegmentedControl'

const views = [
  { value: 'angle', label: '斜视', icon: Layers },
  { value: 'top', label: '俯视', icon: Scan },
] as const

export function ProductViewControl({ view, onChange }: { view: ProductView; onChange: (value: ProductView) => void }) {
  return <SegmentedControl label="实物拍摄角度" value={view} options={views} onValueChange={onChange} />
}
