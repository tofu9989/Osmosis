export type Permission = 'dashboard.view' | 'users.view' | 'users.manage' | 'roles.manage' | 'departments.manage' | 'tasks.manage' | 'approvals.manage' | 'inventory.view' | 'inventory.manage' | 'audit.view'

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

export interface Department {
  id: string
  name: string
  headId: string | null
  headName: string | null
  memberCount: number
}

export interface DepartmentInput {
  name: string
  headId: string | null
}

export interface Person {
  id: string
  name: string
  email: string
}

export type TaskStatus = 'todo' | 'inProgress' | 'done'

export interface Task {
  id: string
  title: string
  description: string | null
  status: TaskStatus
  /** Calendar date (YYYY-MM-DD). */
  dueDate: string | null
  isOverdue: boolean
  assigneeId: string | null
  assigneeName: string | null
  creatorName: string | null
  canEdit: boolean
}

export type ApprovalType = 'leave' | 'expense'
export type ApprovalStatus = 'pending' | 'approved' | 'rejected' | 'cancelled'

export interface Approval {
  id: string
  type: ApprovalType
  status: ApprovalStatus
  requesterName: string
  /** Calendar dates (YYYY-MM-DD), leave only. */
  startDate: string | null
  endDate: string | null
  /** In baht, expenses only. */
  amount: number | null
  reason: string
  createdAt: string
  deciderName: string | null
  decidedAt: string | null
  decisionNote: string | null
}

export interface ApprovalSummary {
  canReview: boolean
  pending: number
}

export interface Product {
  id: string
  sku: string
  name: string
  unit: string
  quantity: number
  minimumQuantity: number
  isLow: boolean
}

export interface StockMovement {
  id: string
  /** Positive when stock came in, negative when it went out. */
  change: number
  balanceAfter: number
  note: string | null
  at: string
  userName: string
  /** Null on movements recorded before emails were stored. */
  userEmail: string | null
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
  department: { id: string, name: string } | null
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
  recentUsers: Pick<User, 'id' | 'name' | 'email' | 'createdAt'>[]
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
  departmentId: string | null
  isActive: boolean
  /** Omit when creating to email an invite, or when updating to keep the current password. */
  password?: string
}
