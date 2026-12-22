import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus, Power } from 'lucide-react'
import { del, get, post, put } from '../../lib/api'
import { normaliseProblem } from '../../lib/problem'
import { formatDecimal, formatInt } from '../../lib/utils'
import { APP_NAME, ROUTES, SEARCH_DEBOUNCE_MS } from '../../config/constants'
import type {
  CategoryRow,
  PagedResult,
  ProductRow,
  ProductWriteRequest,
  SupplierRow,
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
  Textarea,
  Toolbar,
  useToast,
} from '../../components/ui'
import { PageHeader } from '../../components/PageHeader'
import { DataTable, type Column } from '../../components/DataTable'

const PRODUCTS_KEY = ['master', 'products'] as const

interface ProductFormState {
  sku: string
  name: string
  description: string
  categoryId: string
  supplierId: string
  weightKg: string
  volumeM3: string
  isHazmat: boolean
  reorderPoint: string
  reorderQty: string
  isActive: boolean
}

const EMPTY_PRODUCT: ProductFormState = {
  sku: '',
  name: '',
  description: '',
  categoryId: '',
  supplierId: '',
  weightKg: '',
  volumeM3: '',
  isHazmat: false,
  reorderPoint: '',
  reorderQty: '',
  isActive: true,
}

function toForm(row: ProductRow): ProductFormState {
  return {
    sku: row.sku,
    name: row.name,
    description: row.description ?? '',
    categoryId: String(row.categoryId),
    supplierId: row.supplierId === null ? '' : String(row.supplierId),
    weightKg: String(row.weightKg),
    volumeM3: String(row.volumeM3),
    isHazmat: row.isHazmat,
    reorderPoint: row.reorderPoint === null ? '' : String(row.reorderPoint),
    reorderQty: row.reorderQty === null ? '' : String(row.reorderQty),
    isActive: row.isActive,
  }
}

export default function Products() {
  const toast = useToast()
  const queryClient = useQueryClient()

  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [search, setSearch] = useState('')
  const [effectiveSearch, setEffectiveSearch] = useState('')
  const [categoryFilter, setCategoryFilter] = useState('')
  const [activeFilter, setActiveFilter] = useState('')

  const [editorOpen, setEditorOpen] = useState(false)
  const [editingId, setEditingId] = useState<number | null>(null)
  const [editingRowVersion, setEditingRowVersion] = useState<string | null>(null)
  const [form, setForm] = useState<ProductFormState>(EMPTY_PRODUCT)
  const [deactivateTarget, setDeactivateTarget] = useState<ProductRow | null>(null)

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setEffectiveSearch(search.trim())
      setPageNumber(1)
    }, SEARCH_DEBOUNCE_MS)
    return () => window.clearTimeout(handle)
  }, [search])

  const list = useQuery<PagedResult<ProductRow>>({
    queryKey: [...PRODUCTS_KEY, pageNumber, pageSize, effectiveSearch, categoryFilter, activeFilter],
    queryFn: ({ signal }) =>
      get<PagedResult<ProductRow>>('/products', {
        params: {
          page: pageNumber,
          size: pageSize,
          q: effectiveSearch || undefined,
          categoryId: categoryFilter ? Number(categoryFilter) : undefined,
          isActive: activeFilter === '' ? undefined : activeFilter === 'true',
        },
        signal,
      }),
    placeholderData: (previous) => previous,
  })

  const categories = useQuery<PagedResult<CategoryRow>>({
    queryKey: [...PRODUCTS_KEY, 'categories'],
    queryFn: ({ signal }) =>
      get<PagedResult<CategoryRow>>('/categories', {
        params: { page: 1, size: 200, isActive: true },
        signal,
      }),
    staleTime: 60_000,
  })

  const suppliers = useQuery<PagedResult<SupplierRow>>({
    queryKey: [...PRODUCTS_KEY, 'suppliers'],
    queryFn: ({ signal }) =>
      get<PagedResult<SupplierRow>>('/suppliers', {
        params: { page: 1, size: 200, isActive: true },
        signal,
      }),
    staleTime: 60_000,
  })

  const save = useMutation({
    mutationFn: (input: {
      id: number | null
      rowVersion: string | null
      body: ProductWriteRequest
    }) =>
      input.id === null
        ? post<ProductRow>('/products', input.body)
        : put<ProductRow>(`/products/${input.id}`, input.body, {
            ifMatch: input.rowVersion ?? undefined,
          }),
    onSuccess: (saved, input) => {
      toast.success(
        input.id === null ? 'Product created' : 'Product updated',
        `${saved.sku} - ${saved.name}`,
      )
      closeEditor()
      void queryClient.invalidateQueries({ queryKey: PRODUCTS_KEY })
    },
    onError: (error) => {
      toast.error('Could not save product', normaliseProblem(error).message)
    },
  })

  const deactivate = useMutation({
    mutationFn: (id: number) => del<void>(`/products/${id}`),
    onSuccess: () => {
      toast.success('Product deactivated')
      setDeactivateTarget(null)
      void queryClient.invalidateQueries({ queryKey: PRODUCTS_KEY })
    },
    onError: (error) => {
      toast.error('Could not deactivate product', normaliseProblem(error).message)
    },
  })

  function openCreate() {
    setEditingId(null)
    setEditingRowVersion(null)
    setForm({ ...EMPTY_PRODUCT, categoryId: categoryFilter || '' })
    setEditorOpen(true)
  }

  function openEdit(row: ProductRow) {
    setEditingId(row.id)
    setEditingRowVersion(row.rowVersion)
    setForm(toForm(row))
    setEditorOpen(true)
  }

  function closeEditor() {
    setEditorOpen(false)
    setEditingId(null)
    setEditingRowVersion(null)
    setForm(EMPTY_PRODUCT)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const body: ProductWriteRequest = {
      sku: form.sku,
      name: form.name,
      description: form.description.trim() === '' ? null : form.description.trim(),
      categoryId: Number(form.categoryId),
      supplierId: form.supplierId === '' ? null : Number(form.supplierId),
      weightKg: Number(form.weightKg),
      volumeM3: Number(form.volumeM3),
      isHazmat: form.isHazmat,
      reorderPoint: form.reorderPoint.trim() === '' ? null : Number(form.reorderPoint),
      reorderQty: form.reorderQty.trim() === '' ? null : Number(form.reorderQty),
      isActive: form.isActive,
    }

    save.mutate({ id: editingId, rowVersion: editingRowVersion, body })
  }

  const columns: Column<ProductRow>[] = [
    {
      key: 'sku',
      header: 'SKU',
      render: (row) => <span className="font-mono text-xs font-medium text-slate-900">{row.sku}</span>,
    },
    {
      key: 'name',
      header: 'Product',
      render: (row) => (
        <div className="min-w-0">
          <p className="truncate font-medium text-slate-900">{row.name}</p>
          {row.isHazmat ? (
            <span className="text-[11px] font-medium text-warn-700">HAZMAT</span>
          ) : null}
        </div>
      ),
    },
    {
      key: 'category',
      header: 'Category',
      hideOnMobile: true,
      render: (row) => <span className="text-slate-700">{row.categoryName}</span>,
    },
    {
      key: 'supplier',
      header: 'Supplier',
      hideOnMobile: true,
      render: (row) =>
        row.supplierName ? (
          <span className="text-slate-700">{row.supplierName}</span>
        ) : (
          <span className="text-slate-400">&mdash;</span>
        ),
    },
    {
      key: 'weightKg',
      header: 'Weight (kg)',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatDecimal(row.weightKg)}</span>,
    },
    {
      key: 'volumeM3',
      header: 'Volume (m3)',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatDecimal(row.volumeM3)}</span>,
    },
    {
      key: 'isActive',
      header: 'Status',
      render: (row) =>
        row.isActive ? <Badge tone="ok">Active</Badge> : <Badge tone="neutral">Inactive</Badge>,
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
            aria-label={`Edit ${row.sku}`}
          >
            <Pencil className="h-4 w-4" aria-hidden="true" />
          </Button>
          <Button
            variant="ghost"
            size="sm"
            disabled={!row.isActive}
            onClick={() => setDeactivateTarget(row)}
            aria-label={`Deactivate ${row.sku}`}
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
        title="Products"
        subtitle="Catalogue master data: unique SKU, weight and volume greater than zero."
        crumbs={[
          { label: APP_NAME, to: ROUTES.dashboard },
          { label: 'Master data' },
          { label: 'Products' },
        ]}
        actions={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New product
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
              placeholder="SKU or name"
              className="w-56"
            />
          )}
        </Field>

        <Field label="Category">
          {({ id }) => (
            <Select
              id={id}
              value={categoryFilter}
              onChange={(event) => {
                setCategoryFilter(event.target.value)
                setPageNumber(1)
              }}
              className="w-48"
            >
              <option value="">All categories</option>
              {(categories.data?.items ?? []).map((category) => (
                <option key={category.id} value={category.id}>
                  {category.code} - {category.name}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <Field label="Status">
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

      <DataTable<ProductRow>
        caption="Product catalogue"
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
        emptyTitle="No products yet"
        emptyDescription="Create the first product. A product needs a category, a positive weight and a positive volume."
        emptyAction={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New product
          </Button>
        }
      />

      <Modal
        open={editorOpen}
        onClose={closeEditor}
        title={editingId === null ? 'New product' : 'Edit product'}
        description={
          editingId === null ? 'POST /products' : `PUT /products/${editingId}`
        }
        size="lg"
        footer={
          <>
            <Button variant="secondary" onClick={closeEditor} disabled={save.isPending}>
              Cancel
            </Button>
            <Button type="submit" form="product-form" loading={save.isPending}>
              {editingId === null ? 'Create product' : 'Save changes'}
            </Button>
          </>
        }
      >
        {save.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(save.error).message} />
          </div>
        ) : null}

        <form id="product-form" onSubmit={handleSubmit}>
          <div className="grid grid-cols-1 gap-x-4 sm:grid-cols-2">
            <Field label="SKU" required hint="Unique. Stored uppercase.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  value={form.sku}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, sku: event.target.value })}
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
                  value={form.name}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, name: event.target.value })}
                  required
                  maxLength={200}
                />
              )}
            </Field>

            <Field label="Category" required>
              {({ id, invalid }) => (
                <Select
                  id={id}
                  value={form.categoryId}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, categoryId: event.target.value })}
                  required
                >
                  <option value="">Select a category</option>
                  {(categories.data?.items ?? []).map((category) => (
                    <option key={category.id} value={category.id}>
                      {category.code} - {category.name}
                    </option>
                  ))}
                </Select>
              )}
            </Field>

            <Field label="Supplier">
              {({ id }) => (
                <Select
                  id={id}
                  value={form.supplierId}
                  onChange={(event) => setForm({ ...form, supplierId: event.target.value })}
                >
                  <option value="">No supplier</option>
                  {(suppliers.data?.items ?? []).map((supplier) => (
                    <option key={supplier.id} value={supplier.id}>
                      {supplier.code} - {supplier.name}
                    </option>
                  ))}
                </Select>
              )}
            </Field>

            <Field label="Weight (kg)" required hint="Must be greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="0.001"
                  step="0.001"
                  value={form.weightKg}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, weightKg: event.target.value })}
                  required
                />
              )}
            </Field>

            <Field label="Volume (m3)" required hint="Must be greater than zero.">
              {({ id, invalid }) => (
                <Input
                  id={id}
                  type="number"
                  min="0.000001"
                  step="0.000001"
                  value={form.volumeM3}
                  invalid={invalid}
                  onChange={(event) => setForm({ ...form, volumeM3: event.target.value })}
                  required
                />
              )}
            </Field>

            <Field label="Reorder point">
              {({ id }) => (
                <Input
                  id={id}
                  type="number"
                  min="0"
                  step="0.001"
                  value={form.reorderPoint}
                  onChange={(event) => setForm({ ...form, reorderPoint: event.target.value })}
                />
              )}
            </Field>

            <Field label="Reorder quantity">
              {({ id }) => (
                <Input
                  id={id}
                  type="number"
                  min="0"
                  step="0.001"
                  value={form.reorderQty}
                  onChange={(event) => setForm({ ...form, reorderQty: event.target.value })}
                />
              )}
            </Field>
          </div>

          <Field label="Description">
            {({ id }) => (
              <Textarea
                id={id}
                rows={3}
                maxLength={1000}
                value={form.description}
                onChange={(event) => setForm({ ...form, description: event.target.value })}
              />
            )}
          </Field>

          <div className="flex flex-wrap gap-6">
            <Checkbox
              label="Hazardous material"
              checked={form.isHazmat}
              onChange={(event) => setForm({ ...form, isHazmat: event.target.checked })}
            />
            <Checkbox
              label="Active"
              checked={form.isActive}
              onChange={(event) => setForm({ ...form, isActive: event.target.checked })}
            />
          </div>
        </form>
      </Modal>

      <ConfirmDialog
        open={deactivateTarget !== null}
        onClose={() => setDeactivateTarget(null)}
        onConfirm={() => {
          if (deactivateTarget) deactivate.mutate(deactivateTarget.id)
        }}
        title="Deactivate product"
        message={
          deactivateTarget
            ? `${deactivateTarget.sku} - ${deactivateTarget.name} will stop appearing in receipt and order pickers. Existing history is kept.`
            : ''
        }
        confirmLabel="Deactivate"
        tone="danger"
        loading={deactivate.isPending}
      />

      <Toolbar className="mt-3">
        <span className="text-xs text-slate-500">
          {formatInt(list.data?.totalCount)} product(s) &middot; GET /products
        </span>
      </Toolbar>
    </>
  )
}
