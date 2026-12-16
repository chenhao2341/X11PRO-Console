import { ArrowUpRight, Contrast, Monitor, Palette, RefreshCw, SlidersHorizontal } from 'lucide-react'
import { useState, type ComponentProps } from 'react'
import type { Appearance } from '../lib/appearance'
import { appearances } from '../lib/appearance'
import { callBackend } from '../lib/bridge'
import type { MotionPreference } from '../lib/interfaceMotion'
import type { ProductColor } from '../lib/productImages'
import { ProductColorPicker } from './ProductColorPicker'
import { Button, ModalDialog } from './ui/Controls'
import { SegmentedControl } from './ui/SegmentedControl'

const motionOptions = [
  { value: 'system', label: '跟随系统', icon: Monitor },
  { value: 'reduce', label: '减少动效', icon: SlidersHorizontal },
] as const

type ReleaseSource = 'GitHub' | 'GitCode'
type ReleaseCheck = { status: 'unavailable'; notice: string } | {
  status: 'current' | 'available' | 'ahead'
  source: ReleaseSource
  tag: string
  notes: string
  notice: string
}

function releaseStatus(check: ReleaseCheck) {
  if (check.status === 'unavailable') return '暂时无法检查更新。'
  const release = `${check.source === 'GitCode' ? 'GitCode 镜像正式版' : 'GitHub 正式版'} ${check.tag}`
  if (check.status === 'available') return `可更新至 ${release}。`
  if (check.status === 'ahead') return `本机版本高于 ${release}。`
  return `本机版本与 ${release} 一致。`
}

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
  const [checking, setChecking] = useState(false)
  const [release, setRelease] = useState<ReleaseCheck | null>(null)
  const [pageError, setPageError] = useState('')

  async function checkUpdates() {
    setChecking(true)
    setRelease(null)
    setPageError('')
    try {
      setRelease(await callBackend<ReleaseCheck>('updates/check'))
    } catch (error) {
      setRelease({ status: 'unavailable', notice: error instanceof Error ? error.message : '请稍后再试。' })
    } finally {
      setChecking(false)
    }
  }

  async function openReleasePage(source: ReleaseSource) {
    setPageError('')
    try { await callBackend('updates/openReleasePage', { source }) }
    catch (error) { setPageError(error instanceof Error ? error.message : '未能打开默认浏览器。') }
  }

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
    <section className="preferences-section" aria-labelledby="update-preference">
      <div className="preference-row">
        <div><h3 id="update-preference"><RefreshCw size={15} aria-hidden="true" />软件更新</h3>
          <p>手动查询 GitHub，必要时查询 GitCode 镜像。</p></div>
        <Button type="button" onClick={checkUpdates} disabled={checking}>{checking ? '正在检查…' : '检查更新'}</Button>
      </div>
      <div aria-live="polite" role="status">
        {checking && <span className="sr-only">正在查询官方发行版本。</span>}
        {release && <div className="update-status">
          <strong>{releaseStatus(release)}</strong>
          {release.notice && <div>{release.notice}</div>}
        </div>}
      </div>
      {release && release.status !== 'unavailable' && <details className="update-notes">
        <summary>{release.tag} 更新说明</summary>
        <div>{release.notes || '此发行记录没有附带说明。'}</div>
      </details>}
      <div className="update-pages">
        {(['GitHub', 'GitCode'] as const).map(source => <Button key={source} type="button" variant="ghost" size="xs"
          onClick={() => openReleasePage(source)}>{source} 发行页<ArrowUpRight size={13} aria-hidden="true" /></Button>)}
      </div>
      {pageError && <div className="update-status" role="alert">{pageError}</div>}
    </section>
    <footer className="preferences-footer"><code>{appVersion}</code></footer>
  </ModalDialog>
}
