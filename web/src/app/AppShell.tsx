import { Button, makeStyles, mergeClasses, Text, tokens } from '@fluentui/react-components'
import {
  AppsListRegular,
  ArrowExitRegular,
  BoxRegular,
  DesktopRegular,
  GlobeRegular,
  HistoryRegular,
  NavigationRegular,
  PeopleTeamRegular,
  WindowRegular,
} from '@fluentui/react-icons'
import { useState, type ReactElement } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router'
import { useSession, useSignOut } from './session'

const useStyles = makeStyles({
  shell: { display: 'grid', gridTemplateColumns: '220px 1fr', gridTemplateRows: '48px 1fr', minHeight: '100vh', '@media (max-width: 900px)': { gridTemplateColumns: '1fr' } },
  header: {
    gridColumn: '1 / -1',
    display: 'flex',
    alignItems: 'center',
    gap: tokens.spacingHorizontalM,
    paddingInline: tokens.spacingHorizontalL,
    borderBottom: `1px solid ${tokens.colorNeutralStroke2}`,
    backgroundColor: tokens.colorNeutralBackground2,
  },
  title: { fontWeight: tokens.fontWeightSemibold, fontSize: tokens.fontSizeBase400, marginRight: 'auto' },
  menuButton: { display: 'none', '@media (max-width: 900px)': { display: 'inline-flex' } },
  nav: {
    borderRight: `1px solid ${tokens.colorNeutralStroke2}`,
    padding: tokens.spacingVerticalS,
    '@media (max-width: 900px)': { display: 'none', borderRight: 'none', borderBottom: `1px solid ${tokens.colorNeutralStroke2}` },
  },
  navOpen: { '@media (max-width: 900px)': { display: 'block' } },
  list: { listStyle: 'none', margin: 0, padding: 0, display: 'flex', flexDirection: 'column', gap: tokens.spacingVerticalXXS },
  link: {
    display: 'flex',
    alignItems: 'center',
    gap: tokens.spacingHorizontalS,
    padding: `${tokens.spacingVerticalS} ${tokens.spacingHorizontalM}`,
    borderRadius: tokens.borderRadiusMedium,
    color: tokens.colorNeutralForeground1,
    textDecoration: 'none',
    ':hover': { backgroundColor: tokens.colorNeutralBackground1Hover },
    ':focus-visible': { outline: `2px solid ${tokens.colorStrokeFocus2}` },
  },
  active: { backgroundColor: tokens.colorNeutralBackground1Selected, fontWeight: tokens.fontWeightSemibold },
  main: { padding: tokens.spacingHorizontalL, minWidth: 0 },
  visuallyHidden: {
    position: 'absolute',
    width: '1px',
    height: '1px',
    margin: '-1px',
    overflow: 'hidden',
    clipPath: 'inset(50%)',
    whiteSpace: 'nowrap',
  },
})

const menu: { to: string; label: string; icon: ReactElement }[] = [
  { to: '/virtual-machines', label: 'Virtual machines', icon: <DesktopRegular /> },
  { to: '/applications', label: 'Applications', icon: <AppsListRegular /> },
  { to: '/zones', label: 'Zones', icon: <GlobeRegular /> },
  { to: '/operating-systems', label: 'Operating systems', icon: <WindowRegular /> },
  { to: '/products', label: 'Products', icon: <BoxRegular /> },
  { to: '/teams', label: 'Teams', icon: <PeopleTeamRegular /> },
  { to: '/audit', label: 'Audit log', icon: <HistoryRegular /> },
]

export function AppShell() {
  const styles = useStyles()
  const session = useSession()
  const signOut = useSignOut()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)

  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <Button
          className={styles.menuButton}
          appearance="subtle"
          icon={<NavigationRegular />}
          aria-label="Menu"
          aria-expanded={menuOpen}
          aria-controls="main-menu"
          onClick={() => setMenuOpen((open) => !open)}
        />
        <Text className={styles.title}>CMDB</Text>
        <Text>
          <span className={styles.visuallyHidden}>Signed in as </span>
          {session.data?.displayName}
        </Text>
        <Button
          appearance="subtle"
          icon={<ArrowExitRegular />}
          disabledFocusable={signOut.isPending}
          onClick={() => signOut.mutate(undefined, { onSettled: () => navigate('/sign-in', { replace: true }) })}
        >
          Sign out
        </Button>
      </header>
      <nav id="main-menu" aria-label="Main" className={mergeClasses(styles.nav, menuOpen && styles.navOpen)}>
        <ul className={styles.list}>
          {menu.map((item) => (
            <li key={item.to}>
              <NavLink
                to={item.to}
                onClick={() => setMenuOpen(false)}
                className={({ isActive }) => mergeClasses(styles.link, isActive && styles.active)}
              >
                {item.icon}
                {item.label}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
      <main className={styles.main}>
        <Outlet />
      </main>
    </div>
  )
}
