import { Button, Field, Input, makeStyles, Select, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, tokens } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { createProduct, deleteProduct, updateProduct } from '../api/products'
import { productTypeLabels, productTypes, type Product, type ProductInput, type ProductType } from '../api/types'
import { productsKey, refreshInventory, useProducts, useProductUsage } from '../app/queries'
import { usePageTitle } from '../app/usePageTitle'
import { ConfirmDelete } from '../components/ConfirmDelete'
import { DataState } from '../components/DataState'
import { FormDialog } from '../components/FormDialog'
import { PageHeader } from '../components/PageHeader'
import { RowActions } from '../components/RowActions'
import { UsageWarning } from '../components/UsageWarning'
import { needsYes } from '../lib/usage'

const useStyles = makeStyles({ filter: { maxWidth: '240px', marginBottom: tokens.spacingVerticalM } })

/** `yes` agrees to change what everything using the product shows; `checked` is set once Save has been tried. */
type Editing = { product?: Product; input: ProductInput; yes: boolean; checked: boolean }

const blank: ProductInput = { name: '', vendor: null, type: 'Application' }

export function ProductsPage() {
  usePageTitle('Products')
  const styles = useStyles()
  const [params, setParams] = useSearchParams()
  const type = productTypes.find((t) => t === params.get('type'))
  const list = useProducts(type)
  const queryClient = useQueryClient()
  const [editing, setEditing] = useState<Editing | undefined>()
  const [deleting, setDeleting] = useState<Product | undefined>()

  // VM and application pages show these names too.
  const refresh = () =>
    Promise.all([queryClient.invalidateQueries({ queryKey: productsKey }), refreshInventory(queryClient)])
  const save = useMutation({
    mutationFn: ({ product, input }: { product?: Product; input: ProductInput }) =>
      product ? updateProduct(product.id, input) : createProduct(input),
    onSuccess: async () => {
      await refresh()
      setEditing(undefined)
    },
  })
  const remove = useMutation({
    mutationFn: (product: Product) => deleteProduct(product.id),
    onSuccess: async () => {
      await refresh()
      setDeleting(undefined)
    },
  })

  const open = (product?: Product) => {
    save.reset()
    setEditing({ product, input: product ? { name: product.name, vendor: product.vendor, type: product.type } : { ...blank, type: type ?? blank.type }, yes: false, checked: false })
  }
  const usage = useProductUsage(editing?.product?.id)
  const shownChanges = editing?.product !== undefined && editing.input.name.trim() !== editing.product.name
  const set = (change: Partial<ProductInput>) => editing && setEditing({ ...editing, input: { ...editing.input, ...change } })

  return (
    <section>
      <PageHeader title="Products">
        <Button appearance="primary" icon={<AddRegular />} onClick={() => open()}>
          New product
        </Button>
      </PageHeader>
      <Field label="Type" className={styles.filter}>
        <Select value={type ?? ''} onChange={(_, d) => setParams(d.value ? { type: d.value } : {}, { replace: true })}>
          <option value="">All types</option>
          {productTypes.map((t) => (
            <option key={t} value={t}>
              {productTypeLabels[t]}
            </option>
          ))}
        </Select>
      </Field>
      <DataState
        query={list}
        loadingLabel="Loading products…"
        isEmpty={(l) => l.length === 0}
        empty={type ? `No ${productTypeLabels[type].toLocaleLowerCase()} products.` : 'No products yet. Add the first one with New product.'}
      >
        {(products) => (
          <Table aria-label="Products" size="small">
            <TableHeader>
              <TableRow>
                <TableHeaderCell>Name</TableHeaderCell>
                <TableHeaderCell>Vendor</TableHeaderCell>
                <TableHeaderCell>Type</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {products.map((product) => (
                <TableRow key={product.id}>
                  <TableCell>{product.name}</TableCell>
                  <TableCell>{product.vendor}</TableCell>
                  <TableCell>{productTypeLabels[product.type]}</TableCell>
                  <TableCell>
                    <RowActions
                      label={product.name}
                      onEdit={() => open(product)}
                      onDelete={() => {
                        remove.reset()
                        setDeleting(product)
                      }}
                    />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        )}
      </DataState>

      <FormDialog
        open={editing !== undefined}
        title={editing?.product ? 'Edit product' : 'New product'}
        submitting={save.isPending}
        error={save.error}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => {
          if (!editing) return
          setEditing({ ...editing, checked: true })
          if (editing.yes || !needsYes(usage, shownChanges)) save.mutate({ product: editing.product, input: editing.input })
        }}
      >
        {editing && <ProductFields input={editing.input} onChange={set} />}
        {editing?.product && (
          <UsageWarning usage={usage} shownChanges={shownChanges} yes={editing.yes} onYes={(yes) => setEditing({ ...editing, yes })} checked={editing.checked} />
        )}
      </FormDialog>

      <ConfirmDelete
          open={deleting !== undefined}
          itemLabel={deleting?.name ?? ''}
          inUse={deleting && { product: deleting.id }}
          deleting={remove.isPending}
          error={remove.error}
          onConfirm={() => deleting && remove.mutate(deleting)}
          onCancel={() => setDeleting(undefined)}
        />
    </section>
  )
}

/** Name, vendor and type of a product; also used to add a product from the software picker. */
export function ProductFields({ input, onChange, autoFocus = false }: { input: ProductInput; onChange: (change: Partial<ProductInput>) => void; autoFocus?: boolean }) {
  return (
    <>
      <Field label="Name" required hint="Product names are unique, whatever the vendor.">
        <Input value={input.name} autoFocus={autoFocus} onChange={(_, d) => onChange({ name: d.value })} />
      </Field>
      <Field label="Vendor">
        <Input value={input.vendor ?? ''} onChange={(_, d) => onChange({ vendor: d.value || null })} />
      </Field>
      <Field label="Type" required>
        <Select value={input.type} onChange={(_, d) => onChange({ type: d.value as ProductType })}>
          {productTypes.map((t) => (
            <option key={t} value={t}>
              {productTypeLabels[t]}
            </option>
          ))}
        </Select>
      </Field>
    </>
  )
}
