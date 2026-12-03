import { Contrast, Monitor, Palette, SlidersHorizontal } from 'lucide-react'
import type { ComponentProps } from 'react'
import type { Appearance } from '../lib/appearance'
import { appearances } from '../lib/appearance'
import type { MotionPreference } from '../lib/interfaceMotion'
import type { ProductColor } from '../lib/productImages'
import { ProductColorPicker } from './ProductColorPicker'
import { ModalDialog } from './ui/Controls'
import { SegmentedControl } from './ui/SegmentedControl'

const motionOptions = [
  { value: 'system', label: '跟随系统', icon: Monitor },
  { value: 'reduce', label: '减少动效', icon: SlidersHorizontal },
] as const

type PreferencesProps = Pick<ComponentProps<typeof ModalDialog>, 'open' | 'onOpenChange' | 'onCloseAutoFocus'> & {
  appVersion: string
  appearance: Appearance
  onAppearance: (value: Appearance) => void
  color: ProductColor
  onColor: (value: ProductColor) => void
  motion: MotionPreference
  onMotion: (value: MotionPreference) => void
}

export function PreferencesDialog({ appVersion, appearance, onAppearance, color, onColor, motion, onMotion, ...dialog }: PreferencesProps) {
  return <ModalDialog {...dialog} title="软件偏好" panelClass="preferences-dialog">
    <section className="preferences-section" aria-labelledby="theme-preference">
      <h3 id="theme-preference"><Contrast size={15} aria-hidden="true" />界面主题</h3>
      <div className="theme-choices" role="group" aria-labelledby="theme-preference">
        {appearances.map(({ id, label }) => (
          <button type="button" key={id} data-theme-preview={id} aria-pressed={appearance === id} onClick={() => onAppearance(id)}>
            <span className="theme-thumbnail" aria-hidden="true"><i /><i /><i /></span>
            <strong>{label}</strong>
          </button>
        ))}
      </div>
    </section>
    <section className="preferences-section preference-row" aria-labelledby="case-preference">
      <h3 id="case-preference"><Palette size={15} aria-hidden="true" />鼠标外壳</h3>
      <ProductColorPicker value={color} onChange={onColor} />
    </section>
    <section className="preferences-section preference-row" aria-labelledby="motion-preference">
      <div><h3 id="motion-preference"><SlidersHorizontal size={15} aria-hidden="true" />界面动效</h3>
        <p>窗口失焦时暂停产品预览动效</p></div>
      <SegmentedControl label="界面动效" value={motion} options={motionOptions} onValueChange={onMotion} />
    </section>
    <footer className="preferences-footer"><code>{appVersion}</code></footer>
  </ModalDialog>
}
