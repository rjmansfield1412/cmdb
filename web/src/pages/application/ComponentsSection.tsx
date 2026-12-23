import {
  Button,
  Field,
  Input,
  Link,
  makeStyles,
  Select,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableHeaderCell,
  TableRow,
  Text,
  tokens,
} from '@fluentui/react-components'
import { AddRegular, DeleteRegular, EditRegular } from '@fluentui/react-icons'
import { useMutation, useQuery } from '@tanstack/react-query'
import { Fragment, useId, useState } from 'react'
import {
  addComponent,
  addEndpoint,
  linkPlacement,
  placeComponent,
  removeComponent,
  removeEndpoint,
  removePlacement,
  updateComponent,
  updateEndpoint,
} from '../../api/applications'
import {
  componentTypeLabels,
  componentTypes,
  environments,
  exposures,
  type Application,
  type ApplicationComponent,
  type ComponentType,
  type DeploymentEnvironment,
  type Endpoint,
  type EndpointInput,
  type Exposure,
  type Placement,
} from '../../api/types'
import { useProducts, useZones, vmQuery } from '../../app/queries'
import { AppLink } from '../../components/AppLink'
import { ConfirmDelete } from '../../components/ConfirmDelete'
import { FormDialog } from '../../components/FormDialog'
import { ProductPicker } from '../../components/ProductPicker'
import { QuerySelect } from '../../components/QuerySelect'
import { VmPicker } from '../../components/SearchPicker'
import { Section } from '../../components/Section'
import { nothingPicked, type Picked } from '../../lib/picked'
import { counted, joinWords, orNull } from '../../lib/words'

const useStyles = makeStyles({
  card: {
    backgroundColor: tokens.colorNeutralBackground2,
    borderRadius: tokens.borderRadiusMedium,
    padding: tokens.spacingHorizontalM,
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalS,
    minWidth: 0,
  },
  heading: { display: 'flex', alignItems: 'center', flexWrap: 'wrap', gap: tokens.spacingHorizontalS },
  title: { margin: 0, fontSize: tokens.fontSizeBase300, fontWeight: tokens.fontWeightSemibold },
  muted: { color: tokens.colorNeutralForeground3, marginRight: 'auto' },
  subheading: { display: 'flex', alignItems: 'center', justifyContent: 'space-between' },
  scroll: { overflowX: 'auto' },
  table: { minWidth: '640px' },
  url: { overflowWrap: 'anywhere' },
  urlColumn: { width: '34%' },
})

type ComponentForm = { component?: ApplicationComponent; name: string; type: ComponentType; product: Picked }
type PlacementForm = { component: ApplicationComponent; placement?: Placement; vm: Picked; softwareId: string }
type EndpointForm = { component: ApplicationComponent; endpoint?: Endpoint } & Omit<EndpointInput, 'siteName'> & { siteName: string }
type Removal = { label: string; description: string; send: () => Promise<Application> }

/** What an application is made of. Each component shows the VMs it runs on and the URLs that reach it. */
export function ComponentsSection({ application, onSaved }: { application: Application; onSaved: (application: Application) => Promise<void> }) {
  const [component, setComponent] = useState<ComponentForm | undefined>()
  const [placement, setPlacement] = useState<PlacementForm | undefined>()
  const [endpoint, setEndpoint] = useState<EndpointForm | undefined>()
  const [removal, setRemoval] = useState<Removal | undefined>()
  const [checked, setChecked] = useState(false)

  const change = useMutation({
    mutationFn: (send: () => Promise<Application>) => send(),
    onSuccess: async (saved) => {
      await onSaved(saved)
      setComponent(undefined)
      setPlacement(undefined)
      setEndpoint(undefined)
      setRemoval(undefined)
    },
  })
  /** Opens a dialog with no error or validation message left over from the last one. */
  const open = (show: () => void) => {
    change.reset()
    setChecked(false)
    show()
  }

  const saveComponent = (form: ComponentForm) => {
    setChecked(true)
    if (missingName(form) || unpickedProduct(form)) return
    const input = { name: form.name.trim(), type: form.type, productId: form.product.id ?? null }
    change.mutate(() => (form.component ? updateComponent(application.id, form.component.id, input) : addComponent(application.id, input)))
  }
  const savePlacement = (form: PlacementForm) => {
    setChecked(true)
    const vmId = form.vm.id
    if (!vmId) return
    const softwareId = form.softwareId || null
    change.mutate(() =>
      form.placement
        ? linkPlacement(application.id, form.component.id, form.placement.id, softwareId)
        : placeComponent(application.id, form.component.id, vmId, softwareId),
    )
  }
  const saveEndpoint = (form: EndpointForm) => {
    setChecked(true)
    if (!form.url.trim()) return
    const input = { url: form.url.trim(), exposure: form.exposure, environment: form.environment, siteName: orNull(form.siteName) }
    change.mutate(() =>
      form.endpoint
        ? updateEndpoint(application.id, form.component.id, form.endpoint.id, input)
        : addEndpoint(application.id, form.component.id, input),
    )
  }

  return (
    <Section
      title="Components"
      action={
        <Button size="small" icon={<AddRegular />} onClick={() => open(() => setComponent({ name: '', type: 'Web', product: nothingPicked }))}>
          Add component
        </Button>
      }
    >
      {application.components.length === 0 && <Text role="status">No components yet. Add the parts it is made of, such as a front end or a database.</Text>}
      {application.components.map((c) => (
        <ComponentCard
          key={c.id}
          component={c}
          onEdit={() =>
            open(() => setComponent({ component: c, name: c.name, type: c.type, product: c.product ? { text: c.product.name, id: c.product.id } : nothingPicked }))
          }
          onRemove={() => open(() => setRemoval({ label: c.name, description: removalText(c), send: () => removeComponent(application.id, c.id) }))}
          onPlace={() => open(() => setPlacement({ component: c, vm: nothingPicked, softwareId: '' }))}
          onLink={(p) =>
            open(() => setPlacement({ component: c, placement: p, vm: { text: p.virtualMachineName, id: p.virtualMachineId }, softwareId: p.software?.id ?? '' }))
          }
          onRemovePlacement={(p) =>
            open(() =>
              setRemoval({
                label: p.virtualMachineName,
                description: `${c.name} will no longer be recorded as running on ${p.virtualMachineName}. The VM itself stays.`,
                send: () => removePlacement(application.id, c.id, p.id),
              }),
            )
          }
          onAddEndpoint={() => open(() => setEndpoint({ component: c, url: '', exposure: 'External', environment: 'Production', siteName: '' }))}
          onEditEndpoint={(e) =>
            open(() => setEndpoint({ component: c, endpoint: e, url: e.url, exposure: e.exposure, environment: e.environment, siteName: e.siteName ?? '' }))
          }
          onRemoveEndpoint={(e) =>
            open(() => setRemoval({ label: e.url, description: `This removes the URL from ${c.name}.`, send: () => removeEndpoint(application.id, c.id, e.id) }))
          }
        />
      ))}

      <FormDialog
        open={component !== undefined}
        title={component?.component ? `Edit ${component.component.name}` : 'Add component'}
        submitting={change.isPending}
        error={change.error}
        onCancel={() => setComponent(undefined)}
        onSubmit={() => component && saveComponent(component)}
      >
        {component && <ComponentFields form={component} checked={checked} onChange={setComponent} />}
      </FormDialog>
      <FormDialog
        open={placement !== undefined}
        title={placement?.placement ? `Software on ${placement.placement.virtualMachineName}` : `Add VM to ${placement?.component.name ?? 'component'}`}
        submitting={change.isPending}
        error={change.error}
        onCancel={() => setPlacement(undefined)}
        onSubmit={() => placement && savePlacement(placement)}
      >
        {placement && <PlacementFields zoneId={application.zone.id} form={placement} checked={checked} onChange={setPlacement} />}
      </FormDialog>
      <FormDialog
        open={endpoint !== undefined}
        title={endpoint?.endpoint ? 'Edit URL' : `Add URL to ${endpoint?.component.name ?? 'component'}`}
        submitting={change.isPending}
        error={change.error}
        onCancel={() => setEndpoint(undefined)}
        onSubmit={() => endpoint && saveEndpoint(endpoint)}
      >
        {endpoint && <EndpointFields zoneId={application.zone.id} form={endpoint} checked={checked} onChange={setEndpoint} />}
      </FormDialog>
      <ConfirmDelete
        open={removal !== undefined}
        actionLabel="Remove"
        itemLabel={removal?.label ?? ''}
        description={removal?.description}
        deleting={change.isPending}
        error={change.error}
        onConfirm={() => removal && change.mutate(removal.send)}
        onCancel={() => setRemoval(undefined)}
      />
    </Section>
  )
}

function removalText(component: ApplicationComponent): string {
  const parts = [
    component.placements.length > 0 && counted(component.placements.length, 'VM'),
    component.endpoints.length > 0 && counted(component.endpoints.length, 'URL'),
  ].filter((p): p is string => Boolean(p))
  return parts.length > 0 ? `This also removes its links to ${joinWords(parts)}. The VMs themselves stay.` : 'It has no VMs or URLs.'
}

const missingName = (form: ComponentForm) => (form.name.trim() ? undefined : 'Enter a name.')
const unpickedProduct = (form: ComponentForm) =>
  form.product.text.trim() && !form.product.id ? 'Choose a product from the list, or clear the box.' : undefined

function ComponentCard({ component, onEdit, onRemove, onPlace, onLink, onRemovePlacement, onAddEndpoint, onEditEndpoint, onRemoveEndpoint }: {
  component: ApplicationComponent
  onEdit: () => void
  onRemove: () => void
  onPlace: () => void
  onLink: (placement: Placement) => void
  onRemovePlacement: (placement: Placement) => void
  onAddEndpoint: () => void
  onEditEndpoint: (endpoint: Endpoint) => void
  onRemoveEndpoint: (endpoint: Endpoint) => void
}) {
  const styles = useStyles()
  const headingId = useId()
  const { name, type, product, placements, endpoints } = component
  return (
    <article className={styles.card} aria-labelledby={headingId}>
      <div className={styles.heading}>
        <h3 id={headingId} className={styles.title}>
          {name}
        </h3>
        <Text className={styles.muted}>
          {componentTypeLabels[type]}
          {product && `, ${product.name}`}
        </Text>
        <IconButton icon={<EditRegular />} label={`Edit ${name}`} onClick={onEdit} />
        <IconButton icon={<DeleteRegular />} label={`Remove ${name}`} onClick={onRemove} />
      </div>

      <div className={styles.subheading}>
        <Text weight="semibold">Runs on</Text>
        <Button size="small" icon={<AddRegular />} aria-label={`Add VM to ${name}`} onClick={onPlace}>
          Add VM
        </Button>
      </div>
      {placements.length === 0 ? (
        <Text>No VMs recorded.</Text>
      ) : (
        <div className={styles.scroll}>
          <Table aria-label={`VMs running ${name}`} size="small" className={styles.table}>
            <TableHeader>
              <TableRow>
                <TableHeaderCell>VM</TableHeaderCell>
                <TableHeaderCell>Environment</TableHeaderCell>
                <TableHeaderCell>Software</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {placements.map((p) => (
                <TableRow key={p.id}>
                  <TableCell>
                    <AppLink to={`/virtual-machines/${p.virtualMachineId}`}>{p.virtualMachineName}</AppLink>
                  </TableCell>
                  <TableCell>{p.environment}</TableCell>
                  <TableCell>{p.software && `${p.software.productName} ${p.software.version}`}</TableCell>
                  <TableCell>
                    <IconButton icon={<EditRegular />} label={`Change software on ${p.virtualMachineName}`} onClick={() => onLink(p)} />
                    <IconButton icon={<DeleteRegular />} label={`Remove ${p.virtualMachineName} from ${name}`} onClick={() => onRemovePlacement(p)} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <div className={styles.subheading}>
        <Text weight="semibold">URLs</Text>
        <Button size="small" icon={<AddRegular />} aria-label={`Add URL to ${name}`} onClick={onAddEndpoint}>
          Add URL
        </Button>
      </div>
      {endpoints.length === 0 ? (
        <Text>No URLs recorded.</Text>
      ) : (
        <div className={styles.scroll}>
          <Table aria-label={`URLs of ${name}`} size="small" className={styles.table}>
            <TableHeader>
              <TableRow>
                <TableHeaderCell className={styles.urlColumn}>URL</TableHeaderCell>
                <TableHeaderCell>Exposure</TableHeaderCell>
                <TableHeaderCell>Environment</TableHeaderCell>
                <TableHeaderCell>Site name</TableHeaderCell>
                <TableHeaderCell>VMs behind it</TableHeaderCell>
                <TableHeaderCell>Actions</TableHeaderCell>
              </TableRow>
            </TableHeader>
            <TableBody>
              {endpoints.map((e) => (
                <TableRow key={e.id}>
                  <TableCell>
                    <Link href={e.url} target="_blank" rel="noopener noreferrer" className={styles.url}>
                      {e.url}
                    </Link>
                  </TableCell>
                  <TableCell>{e.exposure}</TableCell>
                  <TableCell>{e.environment}</TableCell>
                  <TableCell>{e.siteName}</TableCell>
                  <TableCell>
                    {e.virtualMachines.length === 0
                      ? `No VMs in ${e.environment}`
                      : e.virtualMachines.map((vm, index) => (
                          <Fragment key={vm.id}>
                            {index > 0 && ', '}
                            <AppLink to={`/virtual-machines/${vm.id}`}>{vm.name}</AppLink>
                          </Fragment>
                        ))}
                  </TableCell>
                  <TableCell>
                    <IconButton icon={<EditRegular />} label={`Edit ${e.url}`} onClick={() => onEditEndpoint(e)} />
                    <IconButton icon={<DeleteRegular />} label={`Remove ${e.url}`} onClick={() => onRemoveEndpoint(e)} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}
    </article>
  )
}

const IconButton = ({ icon, label, onClick }: { icon: React.ReactElement; label: string; onClick: () => void }) => (
  <Button size="small" appearance="subtle" icon={icon} aria-label={label} title={label} onClick={onClick} />
)

function ComponentFields({ form, checked, onChange }: { form: ComponentForm; checked: boolean; onChange: (form: ComponentForm) => void }) {
  const products = useProducts()
  return (
    <>
      <Field label="Name" required validationMessage={checked ? missingName(form) : undefined}>
        <Input value={form.name} onChange={(_, d) => onChange({ ...form, name: d.value })} />
      </Field>
      <Field label="Type" required>
        <Select value={form.type} onChange={(_, d) => onChange({ ...form, type: d.value as ComponentType })}>
          {componentTypes.map((t) => (
            <option key={t} value={t}>
              {componentTypeLabels[t]}
            </option>
          ))}
        </Select>
      </Field>
      <ProductPicker
        products={products}
        text={form.product.text}
        onTextChange={(text) => onChange({ ...form, product: { text } })}
        onPick={(p) => onChange({ ...form, product: { text: p.name, id: p.id } })}
        validationMessage={checked ? unpickedProduct(form) : undefined}
      />
    </>
  )
}

function PlacementFields({ zoneId, form, checked, onChange }: {
  zoneId: string
  form: PlacementForm
  checked: boolean
  onChange: (form: PlacementForm) => void
}) {
  const { component, placement, vm } = form
  const software = useQuery({ ...vmQuery(vm.id ?? ''), select: (machine) => machine.software, enabled: vm.id !== undefined })
  const matches = (productId: string) => !component.product || component.product.id === productId
  const none = software.isSuccess && !software.data.some((s) => matches(s.productId))
  return (
    <>
      {!placement && (
        <VmPicker
          zoneId={zoneId}
          exclude={component.placements.map((p) => p.virtualMachineId)}
          value={vm}
          onChange={(picked) => onChange({ ...form, vm: picked, softwareId: '' })}
          validationMessage={checked && !vm.id ? 'Choose a virtual machine.' : undefined}
        />
      )}
      {vm.id && (
        <QuerySelect
          label="Installed software"
          query={software}
          value={form.softwareId}
          emptyOption="Not linked"
          include={(s) => matches(s.productId)}
          option={(s) => ({ value: s.id, label: `${s.productName} ${s.version}` })}
          onChange={(softwareId) => onChange({ ...form, softwareId })}
          hint={none ? `${component.product ? component.product.name : 'Nothing'} is ${component.product ? 'not ' : ''}recorded on ${vm.text}.` : undefined}
        />
      )}
    </>
  )
}

function EndpointFields({ zoneId, form, checked, onChange }: {
  zoneId: string
  form: EndpointForm
  checked: boolean
  onChange: (form: EndpointForm) => void
}) {
  const zone = useZones().data?.find((z) => z.id === zoneId)
  const domainHint = form.exposure === 'External' && zone?.externalDomain ? `External URLs in ${zone.name} must be on ${zone.externalDomain}.` : undefined
  return (
    <>
      <Field
        label="URL"
        required
        hint={domainHint ?? 'Such as https://portal.example.com/orders.'}
        validationMessage={checked && !form.url.trim() ? 'Enter a URL.' : undefined}
      >
        <Input value={form.url} onChange={(_, d) => onChange({ ...form, url: d.value })} autoComplete="off" />
      </Field>
      <Field label="Exposure" required hint="External URLs are for customers. Internal ones are for other services.">
        <Select value={form.exposure} onChange={(_, d) => onChange({ ...form, exposure: d.value as Exposure })}>
          {exposures.map((e) => (
            <option key={e} value={e}>
              {e}
            </option>
          ))}
        </Select>
      </Field>
      <Field label="Environment" required>
        <Select value={form.environment} onChange={(_, d) => onChange({ ...form, environment: d.value as DeploymentEnvironment })}>
          {environments.map((e) => (
            <option key={e} value={e}>
              {e}
            </option>
          ))}
        </Select>
      </Field>
      <Field label="Site name" hint="The IIS site or Tomcat context, if there is one.">
        <Input value={form.siteName} onChange={(_, d) => onChange({ ...form, siteName: d.value })} />
      </Field>
    </>
  )
}
