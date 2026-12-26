import { Link, MessageBar, MessageBarBody, MessageBarTitle } from '@fluentui/react-components'
import { useQuery } from '@tanstack/react-query'
import { useHref, useNavigate } from 'react-router'
import { searchApplications } from '../api/applications'
import { searchVirtualMachines } from '../api/virtualMachines'
import { applicationsKey, vmsKey } from '../app/queries'
import { afterDialogsClose } from '../lib/afterDialogsClose'
import { counted, joinWords } from '../lib/words'

export type InUseFilter = { zone: string } | { os: string } | { product: string } | { owner: string }

/** A link inside a dialog: following it first closes the dialog (`onLeave`) and only then changes page. */
function LeavingLink({ to, onLeave, children }: { to: string; onLeave: () => void; children: string }) {
  const navigate = useNavigate()
  const href = useHref(to)
  return (
    <Link
      inline
      href={href}
      onClick={(event) => {
        if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
        event.preventDefault()
        onLeave()
        afterDialogsClose(() => navigate(to))
      }}
    >
      {children}
    </Link>
  )
}

/** Says how many VMs, and for a zone or team how many applications, use something that could not be deleted, with links to them. */
export function InUseMessage({ filter, message, onLeave }: { filter: InUseFilter; message: string; onLeave: () => void }) {
  // Applications can be searched by zone and by owner only.
  const applicationFilter = 'zone' in filter || 'owner' in filter ? filter : undefined
  const vms = useQuery({
    queryKey: [...vmsKey, 'count', filter],
    queryFn: ({ signal }) => searchVirtualMachines({ ...filter, pageSize: 1 }, signal),
    select: (result) => result.totalCount,
  })
  const applications = useQuery({
    queryKey: [...applicationsKey, 'count', applicationFilter],
    queryFn: ({ signal }) => searchApplications({ ...applicationFilter, pageSize: 1 }, signal),
    select: (result) => result.totalCount,
    enabled: applicationFilter !== undefined,
  })
  const [key, value] = Object.entries(filter)[0]

  const uses = [
    { count: vms.data ?? 0, noun: 'virtual machine', to: `/virtual-machines?${key}=${encodeURIComponent(value)}` },
    { count: applications.data ?? 0, noun: 'application', to: `/applications?${key}=${encodeURIComponent(value)}` },
  ].filter((u) => u.count > 0)
  const total = uses.reduce((sum, u) => sum + u.count, 0)
  const what = joinWords(uses.map((u) => counted(u.count, u.noun)))
  // Component products can't be searched for, but a refusal with no VM behind it can only come from one.
  const onlyComponents = 'product' in filter && vms.data === 0

  return (
    <MessageBar intent="warning" role="alert" layout="multiline">
      <MessageBarBody>
        <MessageBarTitle>In use</MessageBarTitle>
        {onlyComponents
          ? "It can't be deleted: no virtual machine has it installed, but an application component uses it."
          : total > 0
            ? 'owner' in filter
              ? `It can't be deleted: it owns ${what}. Change the owner there first. `
              : `It can't be deleted: ${what} ${total === 1 ? 'uses' : 'use'} it. `
            : message}
        {'product' in filter && total > 0 && 'Application components may use it too. '}
        {uses.map((u, index) => (
          <span key={u.noun}>
            {index > 0 && ' · '}
            <LeavingLink to={u.to} onLeave={onLeave}>
              {uses.length === 1 ? 'Show them' : `Show the ${u.noun}s`}
            </LeavingLink>
          </span>
        ))}
      </MessageBarBody>
    </MessageBar>
  )
}
