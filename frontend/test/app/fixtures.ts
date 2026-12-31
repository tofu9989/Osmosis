import type { Pinia, Store } from 'pinia'

export const allPermissions: Permission[] = ['dashboard.view', 'users.view', 'users.manage', 'roles.manage', 'departments.manage', 'tasks.manage', 'approvals.manage', 'inventory.view', 'inventory.manage', 'audit.view']

export const makeUser = (overrides: Partial<User> = {}): User => ({
  id: 'u1',
  email: 'jane@test.local',
  name: 'Jane',
  role: { id: 'r-user', name: 'User', permissions: [] },
  department: null,
  isActive: true,
  hasPassword: true,
  twoFactorEnabled: false,
  createdAt: '2026-01-01T00:00:00Z',
  lastLoginAt: null,
  ...overrides,
})

export const adminUser = makeUser({ id: 'admin', email: 'admin@test.local', name: 'Admin', role: { id: 'r-admin', name: 'Admin', permissions: allPermissions } })

export const httpError = (statusCode: number, data: object = {}) =>
  Object.assign(new Error(`HTTP ${statusCode}`), { statusCode, data })

/** Gives each test fresh stores on the Pinia instance installed by Nuxt. */
export function resetStores() {
  const pinia = useNuxtApp().$pinia as Pinia & { _s: Map<string, Store> }
  pinia._s.forEach(store => store.$dispose())
  pinia.state.value = {}
}
