export type UserRole = 'User' | 'Admin'

export interface User {
  id: string
  email: string
  name: string
  role: UserRole
  isActive: boolean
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
}

export interface UserInput {
  email: string
  name: string
  role: UserRole
  isActive: boolean
  /** Required when creating; omit when updating to keep the current password. */
  password?: string
}
