import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus, Power } from 'lucide-react'
import { del, get, post, put } from '../../lib/api'
import { normaliseProblem } from '../../lib/problem'
import { formatDecimal, formatInt } from '../../lib/utils'
import { APP_NAME, ROUTES, SEARCH_DEBOUNCE_MS } from '../../config/constants'
import type {
  CartKind,
  CartRow,
  CartStatus,
  CartWriteRequest,
  PagedResult,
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
  Toolbar,
  useToast,
} from '../../components/ui'
import { PageHeader } from '../../components/PageHeader'
import { DataTable, type Column } from '../../components/DataTable'

const CARTS_KEY = ['master', 'carts'] as const

const CART_KINDS: CartKind[] = ['TOTE', 'SHELF', 'PALLET']
const CART_STATUSES: CartStatus[] = ['AVAILABLE', 'ASSIGNED', 'FAULTY']

interface CartFormState {
  code: string
  kind: CartKind
  status: CartStatus
  maxWeightKg: string
  maxVolumeM3: string
  maxLineItems: string
  maxUnits: string
  isActive: boolean
}

const EMPTY_CART: CartFormState = {
  code: '',
  kind: 'TOTE',
  status: 'AVAILABLE',
  maxWeightKg: '',
  maxVolumeM3: '',
  maxLineItems: '',
  maxUnits: '',
  isActive: true,
}

function statusTone(status: CartStatus): 'ok' | 'info' | 'warn' | 'neutral' {
  if (status === 'AVAILABLE') return 'ok'
  if (status === 'ASSIGNED') return 'info'
  if (status === 'FAULTY') return 'warn'
  return 'neutral'
}

export default function Carts() {
  const toast = useToast()
  const queryClient = useQueryClient()

  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [search, setSearch] = useState('')
  const [effectiveSearch, setEffectiveSearch] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [activeFilter, setActiveFilter] = useState('')

  const [editorOpen, setEditorOpen] = useState(false)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [editingRowVersion, setEditingRowVersion] = useState<string | null>(null)
  const [form, setForm] = useState<CartFormState>(EMPTY_CART)
  const [deactivateTarget, setDeactivateTarget] = useState<CartRow | null>(null)

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setEffectiveSearch(search.trim())
      setPageNumber(1)
    }, SEARCH_DEBOUNCE_MS)
    return () => window.clearTimeout(handle)
  }, [search])

  const list = useQuery<PagedResult<CartRow>>({
    queryKey: [...CARTS_KEY, pageNumber, pageSize, effectiveSearch, statusFilter, activeFilter],
    queryFn: ({ signal }) =>
      get<PagedResult<CartRow>>('/carts', {
        params: {
          page: pageNumber,
          size: pageSize,
          q: effectiveSearch || undefined,
          status: statusFilter || undefined,
          isActive: activeFilter === '' ? undefined : activeFilter === 'true',
        },
        signal,
      }),
    placeholderData: (previous) => previous,
  })

  const save = useMutation({
    mutationFn: (input: {
      id: number | null
      rowVersion: string | null
      body: CartWriteRequest
    }) =>
      input.id === null
        ? post<CartRow>('/carts', input.body)
        : put<CartRow>(`/carts/${input.id}`, input.body, {
            ifMatch: input.rowVersion ?? undefined,
          }),
    onSuccess: (saved, input) => {
      toast.success(
        input.id === null ? 'Cart created' : 'Cart updated',
        `${saved.code} - ${saved.kind}`,
      )
      closeEditor()
      void queryClient.invalidateQueries({ queryKey: CARTS_KEY })
    },
    onError: (error) => {
      toast.error('Could not save cart', normaliseProblem(error).message)
    },
  })

  const deactivate = useMutation({
    mutationFn: (id: number) => del<void>(`/carts/${id}`),
    onSuccess: () => {
      toast.success('Cart deactivated')
      setDeactivateTarget(null)
      void queryClient.invalidateQueries({ queryKey: CARTS_KEY })
    },
    onError: (error) => {
      toast.error('Could not deactivate cart', normaliseProblem(error).message)
    },
  })

  function openCreate() {
    setEditingId(null)
    setEditingRowVersion(null)
    setForm(EMPTY_CART)
    setEditorOpen(true)
  }

  function openEdit(row: CartRow) {
    setEditingId(row.id)
    setEditingRowVersion(row.rowVersion)
    setForm({
      code: row.code,
      kind: row.kind,
      status: row.status,
      maxWeightKg: String(row.maxWeightKg),
      maxVolumeM3: String(row.maxVolumeM3),
      maxLineItems: String(row.maxLineItems),
      maxUnits: String(row.maxUnits),
      isActive: row.isActive,
    })
    setEditorOpen(true)
  }

  function closeEditor() {
    setEditorOpen(false)
    setEditingId(null)
    setEditingRowVersion(null)
    setForm(EMPTY_CART)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const body: CartWriteRequest = {
      code: form.code,
      kind: form.kind,
      status: form.status,
      maxWeightKg: Number(form.maxWeightKg),
      maxVolumeM3: Number(form.maxVolumeM3),
      maxLineItems: Number(form.maxLineItems),
      maxUnits: Number(form.maxUnits),
      isActive: form.isActive,
    }

    save.mutate({ id: editingId, rowVersion: editingRowVersion, body })
  }

  const columns: Column<CartRow>[] = [
    {
      key: 'code',
      header: 'Code',
      render: (row) => (
        <span className="font-mono text-xs font-medium text-slate-900">{row.code}</span>
      ),
    },
    {
      key: 'kind',
      header: 'Kind',
      render: (row) => <Badge tone="neutral">{row.kind}</Badge>,
    },
    {
      key: 'status',
      header: 'Status',
      render: (row) => <Badge tone={statusTone(row.status)}>{row.status}</Badge>,
    },
    {
      key: 'maxWeightKg',
      header: 'Max kg',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatDecimal(row.maxWeightKg)}</span>,
    },
    {
      key: 'maxVolumeM3',
      header: 'Max m3',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatDecimal(row.maxVolumeM3)}</span>,
    },
    {
      key: 'maxLineItems',
      header: 'Lines',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatInt(row.maxLineItems)}</span>,
    },
    {
      key: 'maxUnits',
      header: 'Units',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatInt(row.maxUnits)}</span>,
    },
    {
      key: 'isActive',
      header: 'Active',
      render: (row) =>
        row.isActive ? <Badge tone="ok">Yes</Badge> : <Badge tone="neutral">No</Badge>,
    },
    {
      key: 'actions',
      header: '',
      align: 'right',
      render: (row) => (
        <span className="flex justify-end gap-1">
          <Button
            variant="ghost"
            size="sm"
            onClick={() => openEdit(row)}
            aria-label={`Edit ${row.code}`}
          >
            <Pencil className="h-4 w-4" aria-hidden="true" />
          </Button>
          <Button
            variant="ghost"
            size="sm"
            disabled={!row.isActive}
            onClick={() => setDeactivateTarget(row)}
            aria-label={`Deactivate ${row.code}`}
          >
            <Power className="h-4 w-4" aria-hidden="true" />
          </Button>
        </span>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title="Carts"
        subtitle="Cart limits are the FR-015 hard constraint used by batch picking."
        crumbs={[
          { label: APP_NAME, to: ROUTES.dashboard },
          { label: 'Warehouse' },
          { label: 'Carts' },
        ]}
        actions={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New cart
          </Button>
        }
      />

      <Toolbar className="mb-4">
        <Field label="Search">
          {({ id }) => (
            <Input
              id={id}
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="cart code"
              className="w-56"
            />
          )}
        </Field>

        <Field label="Status">
          {({ id }) => (
            <Select
              id={id}
              value={statusFilter}
              onChange={(event) => {
                setStatusFilter(event.target.value)
                setPageNumber(1)
              }}
              className="w-40"
            >
              <option value="">All statuses</option>
              {CART_STATUSES.map((status) => (
                <option key={status} value={status}>
                  {status}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <Field label="Active">
          {({ id }) => (
            <Select
              id={id}
              value={activeFilter}
              onChange={(event) => {
                setActiveFilter(event.target.value)
                setPageNumber(1)
              }}
              className="w-36"
            >
              <option value="">All</option>
              <option value="true">Active</option>
              <option value="false">Inactive</option>
            </Select>
          )}
        </Field>
      </Toolbar>

      <DataTable<CartRow>
        caption="Picking carts"
        columns={columns}
        result={list.data}
        isLoading={list.isLoading}
        error={list.error}
        pageNumber={pageNumber}
        pageSize={pageSize}
        onPageChange={setPageNumber}
        onPageSizeChange={(size) => {
          setPageSize(size)
          setPageNumber(1)
        }}
        onRetry={() => void list.refetch()}
        rowKey={(row) => row.id}
        emptyTitle="No carts yet"
        emptyDescription="A cart needs positive weight, volume, line-item and unit limits."
        emptyAction={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New cart
          </Button>
        }
      />

      <Modal
        open={editorOpen}
        onClose={closeEditor}
        title={editingId === null ? 'New cart' : 'Edit cart'}
        description={editingId === null ? 'POST /carts' : `PUT /carts/${editingId}`}
        size="lg"
        footer={
          <>
            <Button variant="secondary" onClick={closeEditor} disabled={save.isPending}>
              Cancel
            </Button>
            <Button type="submit" form="cart-form" loading={save.isPending}>
              {editingId === null ? 'Create cart' : 'Save changes'}
            </Button>
          </>
        }
      >
        {save.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(save.error).message} />
          </div>
        ) : null}

        <form id="cart-form" onSubmit={handleSubmit}>
          <div className="grid grid-cols-1 gap-x-4 sm:grid-cols-3">
            <Field label="Code" required hint="Unique. Stored uppercase.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  value={form.code}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, code: event.target.value })}
                  required
                  maxLength={32}
                  autoComplete="off"
                />
              )}
            </Field>

            <Field label="Kind" required>
              {({ id }) => (
                <Select
                  id={id}
                  value={form.kind}
                  onChange={(event) =>
                    setForm({ ...form, kind: event.target.value as CartKind })
                  }
                >
                  {CART_KINDS.map((kind) => (
                    <option key={kind} value={kind}>
                      {kind}
                    </option>
                  ))}
                </Select>
              )}
            </Field>

            <Field label="Status" required>
              {({ id }) => (
                <Select
                  id={id}
                  value={form.status}
                  onChange={(event) =>
                    setForm({ ...form, status: event.target.value as CartStatus })
                  }
                >
                  {CART_STATUSES.map((status) => (
                    <option key={status} value={status}>
                      {status}
                    </option>
                  ))}
                </Select>
              )}
            </Field>

            <Field label="Max weight (kg)" required hint="Greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="0.001"
                  step="0.001"
                  value={form.maxWeightKg}
                  invalid={invalid}
                  onChange={(event) =>
                    setForm({ ...form, maxWeightKg: event.target.value })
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
                  value={form.maxVolumeM3}
                  invalid={invalid}
                  onChange={(event) =>
                    setForm({ ...form, maxVolumeM3: event.target.value })
                  }
                  required
                />
              )}
            </Field>

            <Field label="Max line items" required hint="Greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="1"
                  step="1"
                  value={form.maxLineItems}
                  invalid={invalid}
                  onChange={(event) =>
                    setForm({ ...form, maxLineItems: event.target.value })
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
                  value={form.maxUnits}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, maxUnits: event.target.value })}
                  required
                />
              )}
            </Field>
          </div>

          <Checkbox
            label="Active"
            checked={form.isActive}
            onChange={(event) => setForm({ ...form, isActive: event.target.checked })}
          />
        </form>
      </Modal>

      <ConfirmDialog
        open={deactivateTarget !== null}
        onClose={() => setDeactivateTarget(null)}
        onConfirm={() => {
          if (deactivateTarget) deactivate.mutate(deactivateTarget.id)
        }}
        title="Deactivate cart"
        message={
          deactivateTarget
            ? `${deactivateTarget.code} will stop being offered to the batch picker. An ASSIGNED cart cannot be deactivated.`
            : ''
        }
        confirmLabel="Deactivate"
        tone="danger"
        loading={deactivate.isPending}
      />

      <Toolbar className="mt-3">
        <span className="text-xs text-slate-500">
          {formatInt(list.data?.totalCount)} cart(s) &middot; GET /carts
        </span>
      </Toolbar>
    </>
  )
}
