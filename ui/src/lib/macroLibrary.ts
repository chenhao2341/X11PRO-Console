import type { MacroDto, MacroFolder, ProfileDto } from '../types/driver'

export function versionFamily(name: string) {
  return name.replace(/ \((?:导入|DAT|G502) \d+\)$/, '').toLocaleLowerCase('zh-CN')
}

export function bindingLabels(name: string, profiles: ProfileDto[]) {
  return profiles.flatMap(p => p.bindings.flatMap((binding, i) => binding === name ? [p.name + ' · ' + ['中键', '后退侧键', '前进侧键'][i]] : []))
}

type MacroRow = { type: 'macro'; key: string; macro: MacroDto }
type PackRow = { type: 'pack'; key: string; name: string; count: number; expanded: boolean }

export function macroLibraryRows(macros: readonly MacroDto[], search: string, category: string, expandedPacks: ReadonlySet<string>,
  folders: readonly MacroFolder[] = [], flat = false) {
  const query = search.trim().toLocaleLowerCase('zh-CN')
  const loose: MacroRow[] = []
  const packs = new Map<string, MacroRow[]>()
  for (const macro of macros) {
    if (category === '__none__' && macro.category) continue
    if (category !== '__all__' && category !== '__none__' && macro.category !== category) continue
    if (query && ![macro.name, macro.category, macro.pack, macro.note].some(value => value?.toLocaleLowerCase('zh-CN').includes(query))) continue
    const row: MacroRow = { type: 'macro', key: 'macro:' + macro.name, macro }
    if (!macro.pack || flat) {
      loose.push(row)
      continue
    }
    const group = packs.get(macro.pack)
    if (group) group.push(row)
    else packs.set(macro.pack, [row])
  }
  const rows: Array<MacroRow | PackRow> = []
  const ordered = new Set(flat ? [] : folders.map(f => f.name))
  for (const name of Array.from(packs.keys()).reverse()) ordered.add(name)
  for (const name of ordered) {
    const group = packs.get(name) ?? []
    if (!group.length && (category !== '__all__' || (query && !name.toLocaleLowerCase('zh-CN').includes(query)))) continue
    const expanded = expandedPacks.has(name)
    rows.push({ type: 'pack', key: 'pack:' + name, name, count: group.length, expanded })
    if (expanded) rows.push(...group.reverse())
  }
  return rows.concat(loose)
}
