import { Button, Field, Input, makeStyles, Subtitle2, Table, TableBody, TableCell, TableHeader, TableHeaderCell, TableRow, Text, tokens } from '@fluentui/react-components'
import { AddRegular, DeleteRegular, EditRegular } from '@fluentui/react-icons'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useId, useState } from 'react'
import { createProduct } from '../../api/products'
import { installSoftware, uninstallSoftware, updateSoftware } from '../../api/software'
import { productTypeLabels, type InstalledSoftware, type Product, type ProductInput, type VirtualMachine } from '../../api/types'
import { productsKey, useProducts } from '../../app/queries'
import { ConfirmDelete } from '../../components/ConfirmDelete'
import { FormDialog } from '../../components/FormDialog'
import { ProductPicker } from '../../components/ProductPicker'
import { compareVersions } from '../../lib/versionSort'
import { ProductFields } from '../ProductsPage'

const useStyles = makeStyles({
  root: { border: `1px solid ${tokens.colorNeutralStroke2}`, borderRadius: tokens.borderRadiusMedium, padding: tokens.spacingHorizontalM },
  heading: { display: 'flex', alignItems: 'center', justifyContent: 'space-between', marginBottom: tokens.spacingVerticalS },
  title: { margin: 0 },
})

const label = (s: InstalledSoftware) => `${s.productName} ${s.version}`

const byProductThenVersion = (a: InstalledSoftware, b: InstalledSoftware) =>
  a.productName.localeCompare(b.productName, 'en', { sensitivity: 'base' }) || compareVersions(a.version, b.version)

type Install = { text: string; product?: Product; newProduct?: ProductInput; version: string; installPath: string }

/** A VM's installed software: add with the product picker, change version and path, uninstall. */
export function SoftwareSection({ vm, onChanged }: { vm: VirtualMachine; onChanged: (vm: VirtualMachine) => void | Promise<void> }) {
  const styles = useStyles()
  const headingId = useId()
  const products = useProducts()
  const queryClient = useQueryClient()
  const [adding, setAdding] = useState<Install | undefined>()
  const [checked, setChecked] = useState(false)
  const [editing, setEditing] = useState<{ software: InstalledSoftware; version: string; installPath: string } | undefined>()
  const [removing, setRemoving] = useState<InstalledSoftware | undefined>()

  const install = useMutation({
    mutationFn: async (input: Install) => {
      let product = input.product
      if (!product && input.newProduct) {
        product = await createProduct(input.newProduct)
        // Keep the new product in the form, so trying again after a failed install doesn't add it twice.
        const created = product
        setAdding((current) => current && { ...current, product: created, text: created.name, newProduct: undefined })
        await queryClient.invalidateQueries({ queryKey: productsKey })
      }
      if (!product) throw new Error('No product chosen')
      return installSoftware(vm.id, product.id, input.version.trim(), input.installPath.trim() || null)
    },
    onSuccess: async (updated) => {
      await onChanged(updated)
      setAdding(undefined)
    },
  })
  const update = useMutation({
    mutationFn: (input: { software: InstalledSoftware; version: string; installPath: string }) =>
      updateSoftware(vm.id, input.software.id, input.version.trim(), input.installPath.trim() || null),
    onSuccess: async (updated) => {
      await onChanged(updated)
      setEditing(undefined)
    },
  })
  const uninstall = useMutation({
    mutationFn: (software: InstalledSoftware) => uninstallSoftware(vm.id, software.id),
    onSuccess: async (updated) => {
      await onChanged(updated)
      setRemoving(undefined)
    },
  })

  const missingProduct = adding && !adding.product && !adding.newProduct?.name.trim() ? 'Choose a product.' : undefined
  const missingVersion = adding && !adding.version.trim() ? 'Enter the installed version.' : undefined
  const set = (change: Partial<Install>) => adding && setAdding({ ...adding, ...change })

  return (
    <section className={styles.root} aria-labelledby={headingId}>
      <div className={styles.heading}>
        <h2 className={styles.title}>
          <Subtitle2 id={headingId}>Software</Subtitle2>
        </h2>
        <Button
          size="small"
          icon={<AddRegular />}
          onClick={() => {
            install.reset()
            setChecked(false)
            setAdding({ text: '', version: '', installPath: '' })
          }}
        >
          Add software
        </Button>
      </div>
      {vm.software.length === 0 ? (
        <Text role="status">No software recorded on this VM yet.</Text>
      ) : (
        <Table aria-label="Installed software" size="small">
          <TableHeader>
            <TableRow>
              <TableHeaderCell>Product</TableHeaderCell>
              <TableHeaderCell>Vendor</TableHeaderCell>
              <TableHeaderCell>Type</TableHeaderCell>
              <TableHeaderCell>Version</TableHeaderCell>
              <TableHeaderCell>Install path</TableHeaderCell>
              <TableHeaderCell>Actions</TableHeaderCell>
            </TableRow>
          </TableHeader>
          <TableBody>
            {[...vm.software].sort(byProductThenVersion).map((s) => (
              <TableRow key={s.id}>
                <TableCell>{s.productName}</TableCell>
                <TableCell>{s.vendor}</TableCell>
                <TableCell>{productTypeLabels[s.productType]}</TableCell>
                <TableCell>{s.version}</TableCell>
                <TableCell>{s.installPath}</TableCell>
                <TableCell>
                  <Button
                    size="small"
                    appearance="subtle"
                    icon={<EditRegular />}
                    aria-label={`Edit ${label(s)}`}
                    onClick={() => {
                      update.reset()
                      setEditing({ software: s, version: s.version, installPath: s.installPath ?? '' })
                    }}
                  />
                  <Button
                    size="small"
                    appearance="subtle"
                    icon={<DeleteRegular />}
                    aria-label={`Uninstall ${label(s)}`}
                    onClick={() => {
                      uninstall.reset()
                      setRemoving(s)
                    }}
                  />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}

      <FormDialog
        open={adding !== undefined}
        title="Add software"
        submitLabel="Install"
        submitting={install.isPending}
        error={install.error}
        onCancel={() => setAdding(undefined)}
        onSubmit={() => {
          setChecked(true)
          if (adding && !missingProduct && !missingVersion) install.mutate(adding)
        }}
      >
        {adding && (
          <>
          {adding.newProduct ? (
            <>
              <Text weight="semibold">New product</Text>
              <ProductFields autoFocus input={adding.newProduct} onChange={(change) => adding.newProduct && set({ newProduct: { ...adding.newProduct, ...change } })} />
              <Button appearance="subtle" size="small" onClick={() => set({ newProduct: undefined })}>
                Pick an existing product instead
              </Button>
            </>
          ) : (
            <ProductPicker
              products={products}
              text={adding.text}
              validationMessage={checked ? missingProduct : undefined}
              onTextChange={(text) => set({ text, product: undefined })}
              onPick={(product) => set({ text: product.name, product })}
              onAddNew={(name) => set({ product: undefined, newProduct: { name, vendor: null, type: 'Application' } })}
            />
          )}
          <Field label="Version" required validationMessage={checked ? missingVersion : undefined}>
            <Input value={adding.version} onChange={(_, d) => set({ version: d.value })} />
          </Field>
          <Field label="Install path">
            <Input value={adding.installPath} onChange={(_, d) => set({ installPath: d.value })} />
          </Field>
          </>
        )}
      </FormDialog>

      <FormDialog
        open={editing !== undefined}
        title={`Edit ${editing?.software.productName ?? 'software'}`}
        submitting={update.isPending}
        error={update.error}
        onCancel={() => setEditing(undefined)}
        onSubmit={() => editing && update.mutate(editing)}
      >
        {editing && (
          <>
            <Field label="Version" required>
              <Input value={editing.version} onChange={(_, d) => setEditing({ ...editing, version: d.value })} />
            </Field>
            <Field label="Install path">
              <Input value={editing.installPath} onChange={(_, d) => setEditing({ ...editing, installPath: d.value })} />
            </Field>
          </>
        )}
      </FormDialog>

      <ConfirmDelete
          open={removing !== undefined}
          actionLabel="Uninstall"
          itemLabel={removing ? label(removing) : ''}
          description={removing && `This removes ${label(removing)} from ${vm.name}'s software inventory.`}
          deleting={uninstall.isPending}
          error={uninstall.error}
          onConfirm={() => removing && uninstall.mutate(removing)}
          onCancel={() => setRemoving(undefined)}
        />
    </section>
  )
}
