import { describe, expect, it } from 'vitest'
import { defaultColumns, productColumn, readView, writeView, type VmView } from './viewParams'

const id = '3f2504e0-4f89-11d3-9a0c-0305e82c3301'

describe('VM list view in the address', () => {
  it('uses defaults for an empty address', () => {
    const view = readView(new URLSearchParams())
    expect(view).toEqual({
      q: '',
      zone: undefined,
      owner: undefined,
      environment: undefined,
      os: undefined,
      product: undefined,
      productType: undefined,
      sort: 'Name',
      descending: false,
      page: 1,
      columns: defaultColumns,
    })
  })

  it('round-trips every setting', () => {
    const view: VmView = {
      q: 'redis prod',
      zone: id,
      owner: id,
      environment: 'Production',
      os: id,
      product: id,
      productType: 'Database',
      sort: 'Owner',
      descending: true,
      page: 3,
      columns: ['name', 'owner', productColumn(id)],
    }
    expect(readView(writeView(view))).toEqual(view)
  })

  it('leaves defaults out of the address', () => {
    expect(writeView(readView(new URLSearchParams())).toString()).toBe('')
  })

  it('ignores values it does not know and always shows the name column first', () => {
    const view = readView(new URLSearchParams('environment=Moon&sort=Colour&page=-2&cols=owner,bogus,p.not-a-guid'))
    expect(view.environment).toBeUndefined()
    expect(view.sort).toBe('Name')
    expect(view.page).toBe(1)
    expect(view.columns).toEqual(['name', 'owner'])
  })

  it('uses saved columns when the address has none', () => {
    expect(readView(new URLSearchParams(), ['name', 'build']).columns).toEqual(['name', 'build'])
    expect(readView(new URLSearchParams('cols=name,zone'), ['name', 'build']).columns).toEqual(['name', 'zone'])
  })

  it('keeps at most ten product columns', () => {
    const many = Array.from({ length: 12 }, (_, i) => productColumn(`3f2504e0-4f89-11d3-9a0c-0305e82c33${String(i).padStart(2, '0')}`))
    expect(readView(new URLSearchParams(`cols=${['name', ...many].join(',')}`)).columns).toHaveLength(11)
  })
})
