import { useMemo, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ChevronRight, Pencil, Plus, Power } from 'lucide-react'
import { del, get, post, put } from '../../lib/api'
import { normaliseProblem } from '../../lib/problem'
import { cn, formatDecimal, formatInt } from '../../lib/utils'
import { APP_NAME, ROUTES } from '../../config/constants'
import type {
  LocationKind,
  LocationRow,
  LocationTreeNode,
  LocationTreeResponse,
  LocationWriteRequest,
  PagedResult,
  ZoneRow,
  ZoneWriteRequest,
} from '../../types'
import {
  Alert,
  Badge,
  Button,
  Checkbox,
  ConfirmDialog,
  Field,
  Input,
  Modal,
  Select,
  StatCard,
  Textarea,
  Toolbar,
  useToast,
} from '../../components/ui'
import { PageHeader } from '../../components/PageHeader'
import { LoadingState } from '../../components/States'

const TREE_KEY = ['master', 'locations', 'tree'] as const
const ZONES_KEY = ['master', 'zones'] as const

const LOCATION_KINDS: LocationKind[] = ['AISLE', 'RACK', 'SHELF', 'BIN']

function nextKindOf(kind: string): LocationKind | null {
  switch (kind) {
    case 'ZONE':
      return 'AISLE'
    case 'AISLE':
      return 'RACK'
    case 'RACK':
      return 'SHELF'
    case 'SHELF':
      return 'BIN'
    default:
      return null
  }
}

function parentKindOf(kind: LocationKind): LocationKind | null {
  switch (kind) {
    case 'RACK':
      return 'AISLE'
    case 'SHELF':
      return 'RACK'
    case 'BIN':
      return 'SHELF'
    default:
      return null
  }
}

function flatten(nodes: LocationTreeNode[]): LocationTreeNode[] {
  const rows: LocationTreeNode[] = []
  const walk = (list: LocationTreeNode[]) => {
    for (const node of list) {
      rows.push(node)
      walk(node.children)
    }
  }
  walk(nodes)
  return rows
}

/* ------------------------------------------------------------------ */
/* Forms                                                               */
/* ------------------------------------------------------------------ */

interface ZoneFormState {
  code: string
  name: string
  description: string
  isActive: boolean
}

const EMPTY_ZONE: ZoneFormState = { code: '', name: '', description: '', isActive: true }

interface LocationFormState {
  code: string
  name: string
  zoneId: string
  parentId: string
  kind: LocationKind
  maxWeightKg: string
  maxVolumeM3: string
  maxUnits: string
  x: string
  y: string
  isActive: boolean
}

const EMPTY_LOCATION: LocationFormState = {
  code: '',
  name: '',
  zoneId: '',
  parentId: '',
  kind: 'AISLE',
  maxWeightKg: '',
  maxVolumeM3: '',
  maxUnits: '',
  x: '0',
  y: '0',
  isActive: true,
}

function locationFormFromNode(node: LocationTreeNode): LocationFormState {
  return {
    code: node.code,
    name: node.name,
    zoneId: node.zoneId === null ? '' : String(node.zoneId),
    parentId: node.parentId === null ? '' : String(node.parentId),
    kind: node.kind as LocationKind,
    maxWeightKg: node.maxWeightKg === null ? '' : String(node.maxWeightKg),
    maxVolumeM3: node.maxVolumeM3 === null ? '' : String(node.maxVolumeM3),
    maxUnits: node.maxUnits === null ? '' : String(node.maxUnits),
    x: node.x === null ? '0' : String(node.x),
    y: node.y === null ? '0' : String(node.y),
    isActive: node.isActive,
  }
}

/* ------------------------------------------------------------------ */
/* Tree row                                                            */
/* ------------------------------------------------------------------ */

const KIND_TONE: Record<string, 'neutral' | 'info' | 'ok' | 'warn' | 'ext'> = {
  ZONE: 'ext',
  AISLE: 'info',
  RACK: 'neutral',
  SHELF: 'neutral',
  BIN: 'ok',
}

function TreeNodeView({
  node,
  depth,
  collapsed,
  onToggle,
  onEdit,
  onAddChild,
  onDeactivate,
}: {
  node: LocationTreeNode
  depth: number
  collapsed: Set<string>
  onToggle: (nodeId: string) => void
  onEdit: (node: LocationTreeNode) => void
  onAddChild: (node: LocationTreeNode) => void
  onDeactivate: (node: LocationTreeNode) => void
}) {
  const hasChildren = node.children.length > 0
  const isExpanded = !collapsed.has(node.nodeId)
  const childKind = nextKindOf(node.kind)

  return (
    <li>
      <div
        className="flex flex-wrap items-center gap-2 rounded px-2 py-1.5 hover:bg-slate-50"
        style={{ paddingLeft: `${depth * 16 + 8}px` }}
      >
        {hasChildren ? (
          <button
            type="button"
            onClick={() => onToggle(node.nodeId)}
            aria-expanded={isExpanded}
            aria-label={isExpanded ? `Collapse ${node.code}` : `Expand ${node.code}`}
            className="rounded p-0.5 text-slate-500 hover:bg-slate-200"
          >
            <ChevronRight
              className={cn('h-3.5 w-3.5 transition-transform', isExpanded && 'rotate-90')}
              aria-hidden="true"
            />
          </button>
        ) : (
          <span className="w-4" aria-hidden="true" />
        )}

        <Badge tone={KIND_TONE[node.kind] ?? 'neutral'}>{node.kind}</Badge>

        <span className="font-mono text-xs font-medium text-slate-900">{node.code}</span>
        <span className="min-w-0 truncate text-sm text-slate-700">{node.name}</span>

        {!node.isActive ? <Badge tone="neutral">Inactive</Badge> : null}
        {node.isPickable ? <Badge tone="ok">PICK</Badge> : null}

        {node.maxUnits !== null ? (
          <span className="hidden text-[11px] text-slate-500 sm:inline">
            {formatInt(node.maxUnits)} units &middot; {formatDecimal(node.maxWeightKg)} kg &middot;{' '}
            {formatDecimal(node.maxVolumeM3)} m3
          </span>
        ) : null}

        <span className="ml-auto flex gap-1">
          {childKind ? (
            <Button
              variant="ghost"
              size="sm"
              onClick={() => onAddChild(node)}
              aria-label={`Add ${childKind} under ${node.code}`}
              title={`Add ${childKind}`}
            >
              <Plus className="h-4 w-4" aria-hidden="true" />
            </Button>
          ) : null}
          <Button
            variant="ghost"
            size="sm"
            onClick={() => onEdit(node)}
            aria-label={`Edit ${node.code}`}
          >
            <Pencil className="h-4 w-4" aria-hidden="true" />
          </Button>
          <Button
            variant="ghost"
            size="sm"
            disabled={!node.isActive}
            onClick={() => onDeactivate(node)}
            aria-label={`Deactivate ${node.code}`}
          >
            <Power className="h-4 w-4" aria-hidden="true" />
          </Button>
        </span>
      </div>

      {hasChildren && isExpanded ? (
        <ul>
          {node.children.map((child) => (
            <TreeNodeView
              key={child.nodeId}
              node={child}
              depth={depth + 1}
              collapsed={collapsed}
              onToggle={onToggle}
              onEdit={onEdit}
              onAddChild={onAddChild}
              onDeactivate={onDeactivate}
            />
          ))}
        </ul>
      ) : null}
    </li>
  )
}

/* ------------------------------------------------------------------ */
/* Page                                                                */
/* ------------------------------------------------------------------ */

interface DeactivateTarget {
  source: 'ZONE' | 'LOCATION'
  id: number
  code: string
  name: string
}

export default function LocationTree() {
  const toast = useToast()
  const queryClient = useQueryClient()

  const [includeInactive, setIncludeInactive] = useState(true)
  // Collapsed nodes are tracked instead of expanded nodes: an empty set means
  // "everything open", so the tree needs no setState-in-effect initialisation.
  const [collapsed, setCollapsed] = useState<Set<string>>(new Set())

  const [zoneEditorOpen, setZoneEditorOpen] = useState(false)
  const [editingZone, setEditingZone] = useState<LocationTreeNode | null>(null)
  const [zoneForm, setZoneForm] = useState<ZoneFormState>(EMPTY_ZONE)

  const [locationEditorOpen, setLocationEditorOpen] = useState(false)
  const [editingLocation, setEditingLocation] = useState<LocationRow | null>(null)
  const [locationForm, setLocationForm] = useState<LocationFormState>(EMPTY_LOCATION)

  const [deactivateTarget, setDeactivateTarget] = useState<DeactivateTarget | null>(null)

  const tree = useQuery<LocationTreeResponse>({
    queryKey: [...TREE_KEY, includeInactive],
    queryFn: ({ signal }) =>
      get<LocationTreeResponse>('/locations/tree', {
        params: { includeInactive },
        signal,
      }),
  })

  const zones = useQuery<PagedResult<ZoneRow>>({
    queryKey: [...ZONES_KEY, 'options'],
    queryFn: ({ signal }) =>
      get<PagedResult<ZoneRow>>('/zones', { params: { page: 1, size: 200 }, signal }),
    staleTime: 60_000,
  })

  const flatLocations = useMemo(
    () => flatten(tree.data?.zones ?? []).filter((node) => node.source === 'LOCATION'),
    [tree.data],
  )

  const zoneSave = useMutation({
    mutationFn: (input: ZoneWriteRequest & { id: number | null }) => {
      const body: ZoneWriteRequest = {
        code: input.code,
        name: input.name,
        description: input.description,
        isActive: input.isActive,
      }
      return input.id === null
        ? post<ZoneRow>('/zones', body)
        : put<ZoneRow>(`/zones/${input.id}`, body)
    },
    onSuccess: (saved, input) => {
      toast.success(input.id === null ? 'Zone created' : 'Zone updated', `${saved.code} - ${saved.name}`)
      closeZoneEditor()
      invalidateAll()
    },
    onError: (error) => {
      toast.error('Could not save zone', normaliseProblem(error).message)
    },
  })

  const locationSave = useMutation({
    mutationFn: (input: {
      id: number | null
      rowVersion: string | null
      body: LocationWriteRequest
    }) =>
      input.id === null
        ? post<LocationRow>('/locations', input.body)
        : put<LocationRow>(`/locations/${input.id}`, input.body, {
            ifMatch: input.rowVersion ?? undefined,
          }),
    onSuccess: (saved, input) => {
      toast.success(
        input.id === null ? 'Location created' : 'Location updated',
        `${saved.code} - ${saved.name}`,
      )
      closeLocationEditor()
      invalidateAll()
    },
    onError: (error) => {
      toast.error('Could not save location', normaliseProblem(error).message)
    },
  })

  const deactivate = useMutation({
    mutationFn: (target: DeactivateTarget) =>
      target.source === 'ZONE'
        ? del<void>(`/zones/${target.id}`)
        : del<void>(`/locations/${target.id}`),
    onSuccess: (_data, target) => {
      toast.success(`${target.source === 'ZONE' ? 'Zone' : 'Location'} deactivated`, target.code)
      setDeactivateTarget(null)
      invalidateAll()
    },
    onError: (error) => {
      toast.error('Could not deactivate', normaliseProblem(error).message)
    },
  })

  function invalidateAll() {
    void queryClient.invalidateQueries({ queryKey: TREE_KEY })
    void queryClient.invalidateQueries({ queryKey: ZONES_KEY })
  }

  function toggle(nodeId: string) {
    setCollapsed((current) => {
      const next = new Set(current)
      if (next.has(nodeId)) next.delete(nodeId)
      else next.add(nodeId)
      return next
    })
  }

  function expandAll() {
    setCollapsed(new Set())
  }

  function collapseAll() {
    setCollapsed(new Set(flatten(tree.data?.zones ?? []).map((node) => node.nodeId)))
  }

  /* Zone editor ---------------------------------------------------- */

  function openZoneCreate() {
    setEditingZone(null)
    setZoneForm(EMPTY_ZONE)
    setZoneEditorOpen(true)
  }

  function openZoneEdit(node: LocationTreeNode) {
    setEditingZone(node)
    setZoneForm({
      code: node.code,
      name: node.name,
      description: node.description ?? '',
      isActive: node.isActive,
    })
    setZoneEditorOpen(true)
  }

  function closeZoneEditor() {
    setZoneEditorOpen(false)
    setEditingZone(null)
    setZoneForm(EMPTY_ZONE)
  }

  function handleZoneSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    zoneSave.mutate({
      id: editingZone?.entityId ?? null,
      code: zoneForm.code,
      name: zoneForm.name,
      description: zoneForm.description.trim() === '' ? null : zoneForm.description.trim(),
      isActive: zoneForm.isActive,
    })
  }

  /* Location editor ------------------------------------------------ */

  function openLocationCreateForParent(node: LocationTreeNode) {
    const kind = nextKindOf(node.kind)
    if (!kind) return

    setEditingLocation(null)
    setLocationForm({
      code: '',
      name: '',
      zoneId: node.zoneId === null ? '' : String(node.zoneId),
      parentId: node.source === 'ZONE' ? '' : String(node.entityId),
      kind,
      maxWeightKg: node.maxWeightKg === null ? '' : String(node.maxWeightKg),
      maxVolumeM3: node.maxVolumeM3 === null ? '' : String(node.maxVolumeM3),
      maxUnits: node.maxUnits === null ? '' : String(node.maxUnits),
      x: node.x === null ? '0' : String(node.x),
      y: node.y === null ? '0' : String(node.y),
      isActive: true,
    })
    setLocationEditorOpen(true)
  }

  function openLocationEdit(node: LocationTreeNode) {
    const form = locationFormFromNode(node)
    setEditingLocation({
      id: node.entityId,
      code: node.code,
      name: node.name,
      level: node.level,
      kind: node.kind as LocationKind,
      zoneId: node.zoneId ?? 0,
      zoneCode: '',
      parentId: node.parentId,
      parentCode: null,
      maxWeightKg: node.maxWeightKg ?? 0,
      maxVolumeM3: node.maxVolumeM3 ?? 0,
      maxUnits: node.maxUnits ?? 0,
      x: node.x ?? 0,
      y: node.y ?? 0,
      isPickable: node.isPickable,
      isActive: node.isActive,
      rowVersion: node.rowVersion,
      createdAtUtc: '',
      updatedAtUtc: null,
    })
    setLocationForm(form)
    setLocationEditorOpen(true)
  }

  function closeLocationEditor() {
    setLocationEditorOpen(false)
    setEditingLocation(null)
    setLocationForm(EMPTY_LOCATION)
  }

  function handleLocationSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const body: LocationWriteRequest = {
      code: locationForm.code,
      name: locationForm.name,
      zoneId: Number(locationForm.zoneId),
      parentId: locationForm.parentId === '' ? null : Number(locationForm.parentId),
      kind: locationForm.kind,
      maxWeightKg: Number(locationForm.maxWeightKg),
      maxVolumeM3: Number(locationForm.maxVolumeM3),
      maxUnits: Number(locationForm.maxUnits),
      x: Number(locationForm.x),
      y: Number(locationForm.y),
      isActive: locationForm.isActive,
    }

    locationSave.mutate({
      id: editingLocation?.id ?? null,
      rowVersion: editingLocation?.rowVersion ?? null,
      body,
    })
  }

  /* Render --------------------------------------------------------- */

  const summary = tree.data?.summary
  const expectedParentKind = parentKindOf(locationForm.kind)
  const parentOptions = flatLocations.filter(
    (node) =>
      node.zoneId === Number(locationForm.zoneId) &&
      node.kind === expectedParentKind &&
      node.entityId !== editingLocation?.id,
  )

  function handleEdit(node: LocationTreeNode) {
    if (node.source === 'ZONE') openZoneEdit(node)
    else openLocationEdit(node)
  }

  function handleAddChild(node: LocationTreeNode) {
    openLocationCreateForParent(node)
  }

  function handleDeactivate(node: LocationTreeNode) {
    setDeactivateTarget({
      source: node.source,
      id: node.entityId,
      code: node.code,
      name: node.name,
    })
  }

  return (
    <>
      <PageHeader
        title="Location tree"
        subtitle="Zone to Aisle to Rack to Shelf to Bin. Capacity must be greater than zero."
        crumbs={[
          { label: APP_NAME, to: ROUTES.dashboard },
          { label: 'Warehouse' },
          { label: 'Location tree' },
        ]}
        actions={
          <Button onClick={openZoneCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New zone
          </Button>
        }
      />

      <div className="mb-4 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6">
        <StatCard label="Zones" value={formatInt(summary?.zoneCount)} />
        <StatCard label="Aisles" value={formatInt(summary?.aisleCount)} />
        <StatCard label="Racks" value={formatInt(summary?.rackCount)} />
        <StatCard label="Shelves" value={formatInt(summary?.shelfCount)} />
        <StatCard label="Bins" value={formatInt(summary?.binCount)} tone="ok" />
        <StatCard label="Locations" value={formatInt(summary?.locationCount)} />
      </div>

      <Toolbar className="mb-3">
        <Checkbox
          label="Show inactive"
          checked={includeInactive}
          onChange={(event) => setIncludeInactive(event.target.checked)}
        />
        <div className="ml-auto flex gap-2">
          <Button variant="secondary" size="sm" onClick={expandAll}>
            Expand all
          </Button>
          <Button variant="secondary" size="sm" onClick={collapseAll}>
            Collapse all
          </Button>
        </div>
      </Toolbar>

      {tree.isLoading ? <LoadingState label="Loading location tree" rows={6} /> : null}

      {tree.error ? (
        <Alert
          tone="error"
          title="Could not load the location tree"
          action={
            <Button variant="secondary" size="sm" onClick={() => void tree.refetch()}>
              Retry
            </Button>
          }
        >
          {normaliseProblem(tree.error).message}
        </Alert>
      ) : null}

      {tree.data && tree.data.zones.length === 0 ? (
        <Alert tone="info" title="No zones yet">
          Create a zone first. Aisles, racks, shelves and bins live under a zone.
        </Alert>
      ) : null}

      {tree.data && tree.data.zones.length > 0 ? (
        <ul className="divide-y divide-slate-100 rounded-lg border border-slate-200 bg-white py-1">
          {tree.data.zones.map((zone) => (
            <TreeNodeView
              key={zone.nodeId}
              node={zone}
              depth={0}
              collapsed={collapsed}
              onToggle={toggle}
              onEdit={handleEdit}
              onAddChild={handleAddChild}
              onDeactivate={handleDeactivate}
            />
          ))}
        </ul>
      ) : null}

      {/* Zone editor -------------------------------------------------- */}
      <Modal
        open={zoneEditorOpen}
        onClose={closeZoneEditor}
        title={editingZone === null ? 'New zone' : `Edit zone ${editingZone.code}`}
        description={
          editingZone === null ? 'POST /zones' : `PUT /zones/${editingZone.entityId}`
        }
        footer={
          <>
            <Button variant="secondary" onClick={closeZoneEditor} disabled={zoneSave.isPending}>
              Cancel
            </Button>
            <Button type="submit" form="zone-form" loading={zoneSave.isPending}>
              {editingZone === null ? 'Create zone' : 'Save changes'}
            </Button>
          </>
        }
      >
        {zoneSave.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(zoneSave.error).message} />
          </div>
        ) : null}

        <form id="zone-form" onSubmit={handleZoneSubmit}>
          <Field label="Code" required hint="Unique. Stored uppercase.">
            {({ id, invalid }) => (
              <Input
                id={id}
                value={zoneForm.code}
                invalid={invalid}
                onChange={(event) => setZoneForm({ ...zoneForm, code: event.target.value })}
                required
                maxLength={32}
                autoComplete="off"
              />
            )}
          </Field>

          <Field label="Name" required>
            {({ id, invalid }) => (
              <Input
                id={id}
                value={zoneForm.name}
                invalid={invalid}
                onChange={(event) => setZoneForm({ ...zoneForm, name: event.target.value })}
                required
                maxLength={200}
              />
            )}
          </Field>

          <Field label="Description">
            {({ id }) => (
              <Textarea
                id={id}
                rows={2}
                maxLength={500}
                value={zoneForm.description}
                onChange={(event) =>
                  setZoneForm({ ...zoneForm, description: event.target.value })
                }
              />
            )}
          </Field>

          <Checkbox
            label="Active"
            checked={zoneForm.isActive}
            onChange={(event) => setZoneForm({ ...zoneForm, isActive: event.target.checked })}
          />
        </form>
      </Modal>

      {/* Location editor ---------------------------------------------- */}
      <Modal
        open={locationEditorOpen}
        onClose={closeLocationEditor}
        title={
          editingLocation === null
            ? `New ${locationForm.kind.toLowerCase()}`
            : `Edit ${editingLocation.code}`
        }
        description={
          editingLocation === null ? 'POST /locations' : `PUT /locations/${editingLocation.id}`
        }
        size="lg"
        footer={
          <>
            <Button
              variant="secondary"
              onClick={closeLocationEditor}
              disabled={locationSave.isPending}
            >
              Cancel
            </Button>
            <Button type="submit" form="location-form" loading={locationSave.isPending}>
              {editingLocation === null ? 'Create location' : 'Save changes'}
            </Button>
          </>
        }
      >
        {locationSave.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(locationSave.error).message} />
          </div>
        ) : null}

        <form id="location-form" onSubmit={handleLocationSubmit}>
          <div className="grid grid-cols-1 gap-x-4 sm:grid-cols-2">
            <Field label="Code" required hint="Unique. Stored uppercase.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  value={locationForm.code}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, code: event.target.value })
                  }
                  required
                  maxLength={64}
                  autoComplete="off"
                />
              )}
            </Field>

            <Field label="Name" required>
              {({ id, invalid }) => (
                <Input
                  id={id}
                  value={locationForm.name}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, name: event.target.value })
                  }
                  required
                  maxLength={200}
                />
              )}
            </Field>

            <Field label="Zone" required>
              {({ id, invalid }) => (
                <Select
                  id={id}
                  value={locationForm.zoneId}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({
                      ...locationForm,
                      zoneId: event.target.value,
                      parentId: '',
                    })
                  }
                  required
                >
                  <option value="">Select a zone</option>
                  {(zones.data?.items ?? []).map((zone) => (
                    <option key={zone.id} value={zone.id}>
                      {zone.code} - {zone.name}
                    </option>
                  ))}
                </Select>
              )}
            </Field>

            <Field label="Kind" required>
              {({ id }) => (
                <Select
                  id={id}
                  value={locationForm.kind}
                  onChange={(event) => {
                    const kind = event.target.value as LocationKind
                    setLocationForm({
                      ...locationForm,
                      kind,
                      parentId: parentKindOf(kind) === null ? '' : locationForm.parentId,
                    })
                  }}
                >
                  {LOCATION_KINDS.map((kind) => (
                    <option key={kind} value={kind}>
                      {kind}
                    </option>
                  ))}
                </Select>
              )}
            </Field>
          </div>

          {expectedParentKind ? (
            <Field
              label={`Parent ${expectedParentKind.toLowerCase()}`}
              required
              hint="A child must sit under the previous level in the same zone."
            >
              {({ id, invalid }) => (
                <Select
                  id={id}
                  value={locationForm.parentId}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, parentId: event.target.value })
                  }
                  required
                >
                  <option value="">Select a parent</option>
                  {parentOptions.map((node) => (
                    <option key={node.entityId} value={node.entityId}>
                      {node.code} - {node.name}
                    </option>
                  ))}
                </Select>
              )}
            </Field>
          ) : (
            <Alert tone="info" title="Aisle parent">
              An aisle sits directly under the selected zone, so it has no parent location.
            </Alert>
          )}

          <div className="grid grid-cols-1 gap-x-4 sm:grid-cols-3">
            <Field label="Max weight (kg)" required hint="Greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="0.001"
                  step="0.001"
                  value={locationForm.maxWeightKg}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, maxWeightKg: event.target.value })
                  }
                  required
                />
              )}
            </Field>

            <Field label="Max volume (m3)" required hint="Greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="0.000001"
                  step="0.000001"
                  value={locationForm.maxVolumeM3}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, maxVolumeM3: event.target.value })
                  }
                  required
                />
              )}
            </Field>

            <Field label="Max units" required hint="Greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="1"
                  step="1"
                  value={locationForm.maxUnits}
                  invalid={invalid}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, maxUnits: event.target.value })
                  }
                  required
                />
              )}
            </Field>

            <Field label="X (m)">
              {({ id }) => (
                <Input
                  id={id}
                  type="number"
                  min="0"
                  step="0.001"
                  value={locationForm.x}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, x: event.target.value })
                  }
                />
              )}
            </Field>

            <Field label="Y (m)">
              {({ id }) => (
                <Input
                  id={id}
                  type="number"
                  min="0"
                  step="0.001"
                  value={locationForm.y}
                  onChange={(event) =>
                    setLocationForm({ ...locationForm, y: event.target.value })
                  }
                />
              )}
            </Field>
          </div>

          <Checkbox
            label="Active"
            checked={locationForm.isActive}
            onChange={(event) =>
              setLocationForm({ ...locationForm, isActive: event.target.checked })
            }
          />
        </form>
      </Modal>

      <ConfirmDialog
        open={deactivateTarget !== null}
        onClose={() => setDeactivateTarget(null)}
        onConfirm={() => {
          if (deactivateTarget) deactivate.mutate(deactivateTarget)
        }}
        title={`Deactivate ${deactivateTarget?.source === 'ZONE' ? 'zone' : 'location'}`}
        message={
          deactivateTarget
            ? `${deactivateTarget.code} - ${deactivateTarget.name} will stop appearing in put-away suggestions. A node with active children cannot be deactivated.`
            : ''
        }
        confirmLabel="Deactivate"
        tone="danger"
        loading={deactivate.isPending}
      />
    </>
  )
}
