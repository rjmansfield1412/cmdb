import {
  Button,
  Checkbox,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  makeStyles,
  SearchBox,
  Spinner,
  Text,
  tokens,
} from '@fluentui/react-components'
import type { UseQueryResult } from '@tanstack/react-query'
import { useState } from 'react'
import type { Product } from '../api/types'
import { rankByName } from '../lib/fuzzyRank'
import { ErrorMessage } from './DataState'
import { maxProductColumns, productColumn, productIdOf, vmColumns, type ColumnKey } from '../lib/viewParams'

const useStyles = makeStyles({
  content: { display: 'grid', gridTemplateColumns: '1fr 1fr', gap: tokens.spacingHorizontalXL, '@media (max-width: 600px)': { gridTemplateColumns: '1fr' } },
  group: { display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalXS, border: 'none', margin: 0, padding: 0 },
  products: { maxHeight: '320px', overflowY: 'auto', display: 'flex', flexDirection: 'column' },
})

type Props = {
  columns: readonly ColumnKey[]
  products: UseQueryResult<Product[]>
  onApply: (columns: ColumnKey[]) => void
  onCancel: () => void
}

/**
 * Chooses which VM columns to show, plus up to ten catalogue products whose installed versions get a column.
 * The dialog stays mounted and only opens and closes: unmounting an open Fluent dialog can leave the page hidden
 * from screen readers.
 */
export function ColumnPicker({ open, ...props }: Props & { open: boolean }) {
  return (
    <Dialog open={open} onOpenChange={(_, d) => !d.open && props.onCancel()}>
      <DialogSurface>{open && <Choices {...props} />}</DialogSurface>
    </Dialog>
  )
}

function Choices({ columns, products, onApply, onCancel }: Props) {
  const styles = useStyles()
  const [chosen, setChosen] = useState<ColumnKey[]>([...columns])
  const [find, setFind] = useState('')
  const chosenProducts = chosen.filter((c) => productIdOf(c))
  const full = chosenProducts.length >= maxProductColumns

  const toggle = (column: ColumnKey, on: boolean) => setChosen((current) => (on ? [...current, column] : current.filter((c) => c !== column)))

  // VM columns keep their usual order; product columns follow in the order they were chosen.
  const ordered = (): ColumnKey[] => [...vmColumns.map((c) => c.key).filter((k) => chosen.includes(k)), ...chosenProducts]

  const shown = rankByName(products.data ?? [], find, (p) => p.name)
  const isChosen = (p: Product) => chosen.includes(productColumn(p.id))

  return (
        <DialogBody>
          <DialogTitle>Columns</DialogTitle>
          <DialogContent className={styles.content}>
            <fieldset className={styles.group}>
              <legend>
                <Text weight="semibold">Virtual machine</Text>
              </legend>
              {vmColumns.map((c) => (
                <Checkbox
                  key={c.key}
                  label={c.label}
                  checked={chosen.includes(c.key)}
                  disabled={c.key === 'name'}
                  onChange={(_, d) => toggle(c.key, d.checked === true)}
                />
              ))}
            </fieldset>
            <fieldset className={styles.group}>
              <legend>
                <Text weight="semibold">Installed versions of</Text>
              </legend>
              <SearchBox aria-label="Find a product" placeholder="Find a product" value={find} onChange={(_, d) => setFind(d.value)} />
              {full && <Text size={200}>At most {maxProductColumns} product columns.</Text>}
              <div className={styles.products}>
                {products.isPending && <Spinner size="tiny" label="Loading products…" role="status" />}
                {products.isError && <ErrorMessage error={products.error} title="Products could not be loaded" onRetry={() => void products.refetch()} />}
                {products.isSuccess && shown.length === 0 && <Text size={200}>{products.data.length ? 'No products match.' : 'No products in the catalogue yet.'}</Text>}
                {shown.map((p) => (
                  <Checkbox
                    key={p.id}
                    label={p.name}
                    checked={isChosen(p)}
                    disabled={full && !isChosen(p)}
                    onChange={(_, d) => toggle(productColumn(p.id), d.checked === true)}
                  />
                ))}
              </div>
            </fieldset>
          </DialogContent>
          <DialogActions>
            <Button appearance="primary" onClick={() => onApply(ordered())}>
              Apply
            </Button>
            <Button onClick={onCancel}>Cancel</Button>
          </DialogActions>
        </DialogBody>
  )
}
