import { Spinner } from '@fluentui/react-components'
import { lazy, Suspense, type ReactNode } from 'react'
import { Navigate, Route, Routes } from 'react-router'
import { NotFoundPage } from '../pages/NotFoundPage'
import { SignInPage } from '../pages/SignInPage'
import { VmListPage } from '../pages/VmListPage'
import { AppShell } from './AppShell'
import { RequireSignIn } from './RequireSignIn'

// The sign-in page and the VM list (the first screen) load with the app; other pages load when first opened.
const VmPage = lazy(() => import('../pages/VmPage').then((m) => ({ default: m.VmPage })))
const NewVmPage = lazy(() => import('../pages/NewVmPage').then((m) => ({ default: m.NewVmPage })))
const ApplicationListPage = lazy(() => import('../pages/ApplicationListPage').then((m) => ({ default: m.ApplicationListPage })))
const NewApplicationPage = lazy(() => import('../pages/NewApplicationPage').then((m) => ({ default: m.NewApplicationPage })))
const ApplicationPage = lazy(() => import('../pages/ApplicationPage').then((m) => ({ default: m.ApplicationPage })))
const ZonesPage = lazy(() => import('../pages/ZonesPage').then((m) => ({ default: m.ZonesPage })))
const OperatingSystemsPage = lazy(() => import('../pages/OperatingSystemsPage').then((m) => ({ default: m.OperatingSystemsPage })))
const ProductsPage = lazy(() => import('../pages/ProductsPage').then((m) => ({ default: m.ProductsPage })))
const TeamsPage = lazy(() => import('../pages/TeamsPage').then((m) => ({ default: m.TeamsPage })))
const AuditLogPage = lazy(() => import('../pages/AuditLogPage').then((m) => ({ default: m.AuditLogPage })))

const page = (element: ReactNode) => <Suspense fallback={<Spinner size="small" label="Loading page…" role="status" />}>{element}</Suspense>

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/sign-in" element={<SignInPage />} />
      <Route element={<RequireSignIn />}>
        <Route element={<AppShell />}>
          <Route index element={<Navigate to="/virtual-machines" replace />} />
          <Route path="/virtual-machines" element={<VmListPage />} />
          <Route path="/virtual-machines/new" element={page(<NewVmPage />)} />
          <Route path="/virtual-machines/:id" element={page(<VmPage />)} />
          <Route path="/applications" element={page(<ApplicationListPage />)} />
          <Route path="/applications/new" element={page(<NewApplicationPage />)} />
          <Route path="/applications/:id" element={page(<ApplicationPage />)} />
          <Route path="/zones" element={page(<ZonesPage />)} />
          <Route path="/operating-systems" element={page(<OperatingSystemsPage />)} />
          <Route path="/products" element={page(<ProductsPage />)} />
          <Route path="/teams" element={page(<TeamsPage />)} />
          <Route path="/audit" element={page(<AuditLogPage />)} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  )
}
