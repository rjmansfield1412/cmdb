import { Link, MessageBar, MessageBarBody, MessageBarTitle } from '@fluentui/react-components'
import { useQuery } from '@tanstack/react-query'
import { useHref, useNavigate } from 'react-router'
import { searchVirtualMachines } from '../api/virtualMachines'
import { afterDialogsClose } from '../lib/afterDialogsClose'

export type InUseFilter = { zone: string } | { os: string } | { product: string }

const describe = (count: number) => (count === 1 ? '1 virtual machine uses it' : `${count} virtual machines use it`)

/**
 * Says how many VMs use something that could not be deleted, with a link to them. The message sits in a dialog, so
 * following the link first closes the dialog (`onLeave`) and only then changes page.
 */
export function InUseMessage({ filter, message, onLeave }: { filter: InUseFilter; message: string; onLeave: () => void }) {
  const navigate = useNavigate()
  const count = useQuery({
    queryKey: ['vms', 'count', filter],
    queryFn: ({ signal }) => searchVirtualMachines({ ...filter, pageSize: 1 }, signal),
    select: (result) => result.totalCount,
  })
  const [key, value] = Object.entries(filter)[0]
  const to = `/virtual-machines?${key}=${encodeURIComponent(value)}`
  const href = useHref(to)
  return (
    <MessageBar intent="warning" role="alert" layout="multiline">
      <MessageBarBody>
        <MessageBarTitle>In use</MessageBarTitle>
        {count.data !== undefined ? `It can't be deleted: ${describe(count.data)}. ` : `${message} `}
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
          Show them
        </Link>
      </MessageBarBody>
    </MessageBar>
  )
}
