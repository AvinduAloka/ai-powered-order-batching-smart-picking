import { useEffect, useState, type FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Pencil, Plus, Power } from 'lucide-react'
import { del, get, post, put } from '../../lib/api'
import { normaliseProblem } from '../../lib/problem'
import { cn, formatInt } from '../../lib/utils'
import { APP_NAME, ROUTES, SEARCH_DEBOUNCE_MS } from '../../config/constants'
import type {
  CategoryRow,
  CategoryWriteRequest,
  PagedResult,
  SupplierRow,
  SupplierWriteRequest,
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

type Tab = 'categories' | 'suppliers'

const CATEGORIES_KEY = ['master', 'categories'] as const
const SUPPLIERS_KEY = ['master', 'suppliers'] as const

/* ------------------------------------------------------------------ */
/* Categories                                                          */
/* ------------------------------------------------------------------ */

interface CategoryFormState {
  code: string
  name: string
  parentId: string
  isActive: boolean
}

const EMPTY_CATEGORY: CategoryFormState = {
  code: '',
  name: '',
  parentId: '',
  isActive: true,
}

function CategoriesPanel() {
  const toast = useToast()
  const queryClient = useQueryClient()

  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [search, setSearch] = useState('')
  const [effectiveSearch, setEffectiveSearch] = useState('')

  const [editorOpen, setEditorOpen] = useState(false)
  const [editing, setEditing] = useState<CategoryRow | null>(null)
  const [form, setForm] = useState<CategoryFormState>(EMPTY_CATEGORY)
  const [deactivateTarget, setDeactivateTarget] = useState<CategoryRow | null>(null)

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setEffectiveSearch(search.trim())
      setPageNumber(1)
    }, SEARCH_DEBOUNCE_MS)
    return () => window.clearTimeout(handle)
  }, [search])

  const list = useQuery<PagedResult<CategoryRow>>({
    queryKey: [...CATEGORIES_KEY, pageNumber, pageSize, effectiveSearch],
    queryFn: ({ signal }) =>
      get<PagedResult<CategoryRow>>('/categories', {
        params: {
          page: pageNumber,
          size: pageSize,
          q: effectiveSearch || undefined,
        },
        signal,
      }),
    placeholderData: (previous) => previous,
  })

  // Parent picker: the first 200 categories are enough for a single warehouse.
  const parents = useQuery<PagedResult<CategoryRow>>({
    queryKey: [...CATEGORIES_KEY, 'parents'],
    queryFn: ({ signal }) =>
      get<PagedResult<CategoryRow>>('/categories', {
        params: { page: 1, size: 200 },
        signal,
      }),
    staleTime: 60_000,
  })

  const save = useMutation({
    mutationFn: (input: CategoryWriteRequest & { id: number | null }) => {
      const body: CategoryWriteRequest = {
        code: input.code,
        name: input.name,
        parentId: input.parentId,
        isActive: input.isActive,
      }
      return input.id === null
        ? post<CategoryRow>('/categories', body)
        : put<CategoryRow>(`/categories/${input.id}`, body)
    },
    onSuccess: (saved, input) => {
      toast.success(
        input.id === null ? 'Category created' : 'Category updated',
        `${saved.code} - ${saved.name}`,
      )
      closeEditor()
      void queryClient.invalidateQueries({ queryKey: CATEGORIES_KEY })
    },
    onError: (error) => {
      toast.error('Could not save category', normaliseProblem(error).message)
    },
  })

  const deactivate = useMutation({
    mutationFn: (id: number) => del<void>(`/categories/${id}`),
    onSuccess: () => {
      toast.success('Category deactivated')
      setDeactivateTarget(null)
      void queryClient.invalidateQueries({ queryKey: CATEGORIES_KEY })
    },
    onError: (error) => {
      toast.error('Could not deactivate category', normaliseProblem(error).message)
    },
  })

  function openCreate() {
    setEditing(null)
    setForm(EMPTY_CATEGORY)
    setEditorOpen(true)
  }

  function openEdit(row: CategoryRow) {
    setEditing(row)
    setForm({
      code: row.code,
      name: row.name,
      parentId: row.parentId === null ? '' : String(row.parentId),
      isActive: row.isActive,
    })
    setEditorOpen(true)
  }

  function closeEditor() {
    setEditorOpen(false)
    setEditing(null)
    setForm(EMPTY_CATEGORY)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    save.mutate({
      id: editing?.id ?? null,
      code: form.code,
      name: form.name,
      parentId: form.parentId === '' ? null : Number(form.parentId),
      isActive: form.isActive,
    })
  }

  const parentOptions = (parents.data?.items ?? []).filter(
    (category) => category.id !== editing?.id,
  )

  const columns: Column<CategoryRow>[] = [
    {
      key: 'code',
      header: 'Code',
      render: (row) => (
        <span className="font-mono text-xs font-medium text-slate-900">{row.code}</span>
      ),
    },
    {
      key: 'name',
      header: 'Category',
      render: (row) => <span className="font-medium text-slate-900">{row.name}</span>,
    },
    {
      key: 'parent',
      header: 'Parent',
      hideOnMobile: true,
      render: (row) =>
        row.parentName ? (
          <span className="text-slate-700">{row.parentName}</span>
        ) : (
          <span className="text-slate-400">&mdash;</span>
        ),
    },
    {
      key: 'productCount',
      header: 'Products',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatInt(row.productCount)}</span>,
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
      <Toolbar className="mb-4">
        <Field label="Search">
          {({ id }) => (
            <Input
              id={id}
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="code or name"
              className="w-56"
            />
          )}
        </Field>
        <div className="ml-auto">
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New category
          </Button>
        </div>
      </Toolbar>

      <DataTable<CategoryRow>
        caption="Product categories"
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
        emptyTitle="No categories yet"
        emptyDescription="A product must belong to a category, so create a category first."
        emptyAction={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New category
          </Button>
        }
      />

      <Modal
        open={editorOpen}
        onClose={closeEditor}
        title={editing === null ? 'New category' : 'Edit category'}
        description={editing === null ? 'POST /categories' : `PUT /categories/${editing.id}`}
        footer={
          <>
            <Button variant="secondary" onClick={closeEditor} disabled={save.isPending}>
              Cancel
            </Button>
            <Button type="submit" form="category-form" loading={save.isPending}>
              {editing === null ? 'Create category' : 'Save changes'}
            </Button>
          </>
        }
      >
        {save.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(save.error).message} />
          </div>
        ) : null}

        <form id="category-form" onSubmit={handleSubmit}>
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

          <Field label="Parent category" hint="Optional. A category can be its own tree node.">
            {({ id }) => (
              <Select
                id={id}
                value={form.parentId}
                onChange={(event) => setForm({ ...form, parentId: event.target.value })}
              >
                <option value="">No parent</option>
                {parentOptions.map((category) => (
                  <option key={category.id} value={category.id}>
                    {category.code} - {category.name}
                  </option>
                ))}
              </Select>
            )}
          </Field>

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
        title="Deactivate category"
        message={
          deactivateTarget
            ? `${deactivateTarget.code} - ${deactivateTarget.name} will be hidden from product forms. A category with active products cannot be deactivated.`
            : ''
        }
        confirmLabel="Deactivate"
        tone="danger"
        loading={deactivate.isPending}
      />

      <Toolbar className="mt-3">
        <span className="text-xs text-slate-500">
          {formatInt(list.data?.totalCount)} categor(ies) &middot; GET /categories
        </span>
      </Toolbar>
    </>
  )
}

/* ------------------------------------------------------------------ */
/* Suppliers                                                           */
/* ------------------------------------------------------------------ */

interface SupplierFormState {
  code: string
  name: string
  contactEmail: string
  isActive: boolean
}

const EMPTY_SUPPLIER: SupplierFormState = {
  code: '',
  name: '',
  contactEmail: '',
  isActive: true,
}

function SuppliersPanel() {
  const toast = useToast()
  const queryClient = useQueryClient()

  const [pageNumber, setPageNumber] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [search, setSearch] = useState('')
  const [effectiveSearch, setEffectiveSearch] = useState('')

  const [editorOpen, setEditorOpen] = useState(false)
  const [editing, setEditing] = useState<SupplierRow | null>(null)
  const [form, setForm] = useState<SupplierFormState>(EMPTY_SUPPLIER)
  const [deactivateTarget, setDeactivateTarget] = useState<SupplierRow | null>(null)

  useEffect(() => {
    const handle = window.setTimeout(() => {
      setEffectiveSearch(search.trim())
      setPageNumber(1)
    }, SEARCH_DEBOUNCE_MS)
    return () => window.clearTimeout(handle)
  }, [search])

  const list = useQuery<PagedResult<SupplierRow>>({
    queryKey: [...SUPPLIERS_KEY, pageNumber, pageSize, effectiveSearch],
    queryFn: ({ signal }) =>
      get<PagedResult<SupplierRow>>('/suppliers', {
        params: {
          page: pageNumber,
          size: pageSize,
          q: effectiveSearch || undefined,
        },
        signal,
      }),
    placeholderData: (previous) => previous,
  })

  const save = useMutation({
    mutationFn: (input: SupplierWriteRequest & { id: number | null }) => {
      const body: SupplierWriteRequest = {
        code: input.code,
        name: input.name,
        contactEmail: input.contactEmail,
        isActive: input.isActive,
      }
      return input.id === null
        ? post<SupplierRow>('/suppliers', body)
        : put<SupplierRow>(`/suppliers/${input.id}`, body)
    },
    onSuccess: (saved, input) => {
      toast.success(
        input.id === null ? 'Supplier created' : 'Supplier updated',
        `${saved.code} - ${saved.name}`,
      )
      closeEditor()
      void queryClient.invalidateQueries({ queryKey: SUPPLIERS_KEY })
    },
    onError: (error) => {
      toast.error('Could not save supplier', normaliseProblem(error).message)
    },
  })

  const deactivate = useMutation({
    mutationFn: (id: number) => del<void>(`/suppliers/${id}`),
    onSuccess: () => {
      toast.success('Supplier deactivated')
      setDeactivateTarget(null)
      void queryClient.invalidateQueries({ queryKey: SUPPLIERS_KEY })
    },
    onError: (error) => {
      toast.error('Could not deactivate supplier', normaliseProblem(error).message)
    },
  })

  function openCreate() {
    setEditing(null)
    setForm(EMPTY_SUPPLIER)
    setEditorOpen(true)
  }

  function openEdit(row: SupplierRow) {
    setEditing(row)
    setForm({
      code: row.code,
      name: row.name,
      contactEmail: row.contactEmail ?? '',
      isActive: row.isActive,
    })
    setEditorOpen(true)
  }

  function closeEditor() {
    setEditorOpen(false)
    setEditing(null)
    setForm(EMPTY_SUPPLIER)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    save.mutate({
      id: editing?.id ?? null,
      code: form.code,
      name: form.name,
      contactEmail: form.contactEmail.trim() === '' ? null : form.contactEmail.trim(),
      isActive: form.isActive,
    })
  }

  const columns: Column<SupplierRow>[] = [
    {
      key: 'code',
      header: 'Code',
      render: (row) => (
        <span className="font-mono text-xs font-medium text-slate-900">{row.code}</span>
      ),
    },
    {
      key: 'name',
      header: 'Supplier',
      render: (row) => <span className="font-medium text-slate-900">{row.name}</span>,
    },
    {
      key: 'contactEmail',
      header: 'Contact',
      hideOnMobile: true,
      render: (row) =>
        row.contactEmail ? (
          <span className="text-slate-600">{row.contactEmail}</span>
        ) : (
          <span className="text-slate-400">&mdash;</span>
        ),
    },
    {
      key: 'productCount',
      header: 'Products',
      align: 'right',
      hideOnMobile: true,
      render: (row) => <span className="tabular-nums">{formatInt(row.productCount)}</span>,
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
      <Toolbar className="mb-4">
        <Field label="Search">
          {({ id }) => (
            <Input
              id={id}
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="code or name"
              className="w-56"
            />
          )}
        </Field>
        <div className="ml-auto">
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New supplier
          </Button>
        </div>
      </Toolbar>

      <DataTable<SupplierRow>
        caption="Suppliers"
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
        emptyTitle="No suppliers yet"
        emptyDescription="Suppliers are the source of inbound receipts."
        emptyAction={
          <Button onClick={openCreate}>
            <Plus className="mr-1 h-4 w-4" aria-hidden="true" />
            New supplier
          </Button>
        }
      />

      <Modal
        open={editorOpen}
        onClose={closeEditor}
        title={editing === null ? 'New supplier' : 'Edit supplier'}
        description={editing === null ? 'POST /suppliers' : `PUT /suppliers/${editing.id}`}
        footer={
          <>
            <Button variant="secondary" onClick={closeEditor} disabled={save.isPending}>
              Cancel
            </Button>
            <Button type="submit" form="supplier-form" loading={save.isPending}>
              {editing === null ? 'Create supplier' : 'Save changes'}
            </Button>
          </>
        }
      >
        {save.error ? (
          <div className="mb-4">
            <Alert tone="error" title={normaliseProblem(save.error).message} />
          </div>
        ) : null}

        <form id="supplier-form" onSubmit={handleSubmit}>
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

          <Field label="Contact email">
            {({ id }) => (
              <Input
                id={id}
                type="email"
                value={form.contactEmail}
                onChange={(event) => setForm({ ...form, contactEmail: event.target.value })}
                maxLength={256}
              />
            )}
          </Field>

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
        title="Deactivate supplier"
        message={
          deactivateTarget
            ? `${deactivateTarget.code} - ${deactivateTarget.name} will be hidden from product forms. A supplier with active products cannot be deactivated.`
            : ''
        }
        confirmLabel="Deactivate"
        tone="danger"
        loading={deactivate.isPending}
      />

      <Toolbar className="mt-3">
        <span className="text-xs text-slate-500">
          {formatInt(list.data?.totalCount)} supplier(s) &middot; GET /suppliers
        </span>
      </Toolbar>
    </>
  )
}

/* ------------------------------------------------------------------ */
/* Page                                                                */
/* ------------------------------------------------------------------ */

export default function CategoriesSuppliers() {
  const [tab, setTab] = useState<Tab>('categories')

  return (
    <>
      <PageHeader
        title="Categories & Suppliers"
        subtitle="Supporting master data for the product catalogue."
        crumbs={[
          { label: APP_NAME, to: ROUTES.dashboard },
          { label: 'Master data' },
          { label: 'Categories & Suppliers' },
        ]}
      />

      <div className="mb-4 flex gap-1 border-b border-slate-200" role="tablist">
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'categories'}
          onClick={() => setTab('categories')}
          className={cn(
            '-mb-px border-b-2 px-4 py-2 text-sm font-medium transition-colors',
            tab === 'categories'
              ? 'border-brand-600 text-brand-700'
              : 'border-transparent text-slate-600 hover:text-slate-900',
          )}
        >
          Categories
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'suppliers'}
          onClick={() => setTab('suppliers')}
          className={cn(
            '-mb-px border-b-2 px-4 py-2 text-sm font-medium transition-colors',
            tab === 'suppliers'
              ? 'border-brand-600 text-brand-700'
              : 'border-transparent text-slate-600 hover:text-slate-900',
          )}
        >
          Suppliers
        </button>
      </div>

      {tab === 'categories' ? <CategoriesPanel /> : <SuppliersPanel />}
    </>
  )
}
