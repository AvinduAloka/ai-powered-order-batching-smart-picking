// list endpoints - envelope
export interface PagedResult<T> {
  items: T[]
  pageNumber: number
  pageSize: number
  totalCount: number
  totalPages: number
}

export interface ProblemDetails {
  type: string
  code?: string
  title: string
  status: number
  detail: string
  instance: string
  correlationId: string
  timestampUtc: string
  errors?: Record<string, string[]>
}

export type RoleCode = 'ADMIN' | 'MANAGER' | 'EMPLOYEE'

export interface LoginRequest {
  username: string
  password: string
}

export interface AuthUser {
  userId: string
  username: string
  fullName: string
  roleCode: RoleCode
  employeeId: number | null
  permissions: string[]
}

export interface LoginResponse {
  accessToken: string
  expiresAtUtc: string
  user: AuthUser
}

export interface MetaTimeDto {
  serverTimeUtc: string
}

export interface UserRow {
  id: string
  username: string
  fullName: string
  email: string | null
  isActive: boolean
  roles: string[]
  employeeId: number | null
  lastLoginAtUtc: string | null
}

export interface UserListResponse {
  total: number
  page: number
  size: number
  rows: UserRow[]
}

// M2 — Product and Location Master Data

export type LocationKind = 'AISLE' | 'RACK' | 'SHELF' | 'BIN'
export type CartKind = 'TOTE' | 'SHELF' | 'PALLET'
export type CartStatus = 'AVAILABLE' | 'ASSIGNED' | 'FAULTY'

export interface ProductRow {
  id: number
  sku: string
  name: string
  description: string | null
  categoryId: number
  categoryName: string
  supplierId: number | null
  supplierName: string | null
  weightKg: number
  volumeM3: number
  isHazmat: boolean
  reorderPoint: number | null
  reorderQty: number | null
  isActive: boolean
  rowVersion: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface ProductWriteRequest {
  sku: string
  name: string
  description: string | null
  categoryId: number
  supplierId: number | null
  weightKg: number
  volumeM3: number
  isHazmat: boolean
  reorderPoint: number | null
  reorderQty: number | null
  isActive: boolean
}

export interface ProductLookupRow {
  id: number
  sku: string
  name: string
}

export interface CategoryRow {
  id: number
  code: string
  name: string
  parentId: number | null
  parentName: string | null
  productCount: number
  isActive: boolean
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface CategoryWriteRequest {
  code: string
  name: string
  parentId: number | null
  isActive: boolean
}

export interface SupplierRow {
  id: number
  code: string
  name: string
  contactEmail: string | null
  productCount: number
  isActive: boolean
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface SupplierWriteRequest {
  code: string
  name: string
  contactEmail: string | null
  isActive: boolean
}

export interface ZoneRow {
  id: number
  code: string
  name: string
  description: string | null
  locationCount: number
  isActive: boolean
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface ZoneWriteRequest {
  code: string
  name: string
  description: string | null
  isActive: boolean
}

export interface LocationRow {
  id: number
  code: string
  name: string
  level: number
  kind: LocationKind
  zoneId: number
  zoneCode: string
  parentId: number | null
  parentCode: string | null
  maxWeightKg: number
  maxVolumeM3: number
  maxUnits: number
  x: number
  y: number
  isPickable: boolean
  isActive: boolean
  rowVersion: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface LocationWriteRequest {
  code: string
  name: string
  zoneId: number
  parentId: number | null
  kind: LocationKind
  maxWeightKg: number
  maxVolumeM3: number
  maxUnits: number
  x: number
  y: number
  isActive: boolean
}

export interface LocationTreeNode {
  nodeId: string
  entityId: number
  source: 'ZONE' | 'LOCATION'
  zoneId: number | null
  parentId: number | null
  code: string
  name: string
  level: number
  kind: string
  description: string | null
  isActive: boolean
  isPickable: boolean
  maxWeightKg: number | null
  maxVolumeM3: number | null
  maxUnits: number | null
  x: number | null
  y: number | null
  rowVersion: string | null
  children: LocationTreeNode[]
}

export interface LocationTreeSummary {
  zoneCount: number
  aisleCount: number
  rackCount: number
  shelfCount: number
  binCount: number
  locationCount: number
  activeLocationCount: number
}

export interface LocationTreeResponse {
  zones: LocationTreeNode[]
  summary: LocationTreeSummary
}

export interface CartRow {
  id: number
  code: string
  kind: CartKind
  status: CartStatus
  maxWeightKg: number
  maxVolumeM3: number
  maxLineItems: number
  maxUnits: number
  isActive: boolean
  rowVersion: string | null
  createdAtUtc: string
  updatedAtUtc: string | null
}

export interface CartWriteRequest {
  code: string
  kind: CartKind
  status: CartStatus
  maxWeightKg: number
  maxVolumeM3: number
  maxLineItems: number
  maxUnits: number
  isActive: boolean
}
