export type Permission = 'dashboard.view' | 'users.view' | 'users.manage' | 'roles.manage' | 'audit.view'

export interface UserRole {
  id: string
  name: string
  permissions: Permission[]
}

export interface Role extends UserRole {
  isSystem: boolean
  userCount: number
}

export interface RoleInput {
  name: string
  permissions: Permission[]
}

export interface AuditEntry {
  id: number
  at: string
  action: string
  actorEmail: string | null
  target: string
  details: string | null
  ipAddress: string | null
}

export interface User {
  id: string
  email: string
  name: string
  role: UserRole
  isActive: boolean
  /** False until an invited user has chosen a password. */
  hasPassword: boolean
  twoFactorEnabled: boolean
  createdAt: string
  lastLoginAt: string | null
}

export interface LoginResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface Paged<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export interface DashboardStats {
  totalUsers: number
  activeUsers: number
  adminUsers: number
  newUsersLast30Days: number
  recentUsers: User[]
  daily: { date: string, newUsers: number, signIns: number }[]
}

export interface ImportRowError {
  line: number
  message: string
}

export interface UserInput {
  email: string
  name: string
  roleId: string
  isActive: boolean
  /** Omit when creating to email an invite, or when updating to keep the current password. */
  password?: string
}
