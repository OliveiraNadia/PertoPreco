import { useState } from 'react';
import { Plus, Pencil, Ban, Search, Barcode } from 'lucide-react';
import { useAsync, useDebounced } from '../hooks/useAsync';
import { productsApi } from '../api/services';
import { ApiError } from '../api/client';
import type { PackageUnit, Product, ProductInput } from '../api/types';
import { Badge, Button, Card, ConfirmDialog, EmptyState, ErrorState, Field, Input, Modal, PageHeader, Select, Spinner } from '../components/ui';
import { useToast } from '../components/Toast';
import { validators } from '../utils/format';

const units: PackageUnit[] = ['un', 'g', 'kg', 'ml', 'L'];

export default function Products() {
  const [search, setSearch] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [status, setStatus] = useState('Active');
  const term = useDebounced(search);
  const categories = useAsync(() => productsApi.categories(), []);
  const { data, error, loading, reload } = useAsync(() => productsApi.list({ search: term, categoryId, status, pageSize: 100 }), [term, categoryId, status]);
  const [editing, setEditing] = useState<Product | 'new' | null>(null);
  const [toDelete, setToDelete] = useState<Product | null>(null);
  const [busy, setBusy] = useState(false);
  const toast = useToast();

  const remove = async () => {
    if (!toDelete) return;
    setBusy(true);
    try {
      await productsApi.remove(toDelete.id);
      toast.success(`${toDelete.name} foi inativado.`);
      setToDelete(null);
      await reload();
    } catch (e) { toast.error((e as Error).message); } finally { setBusy(false); }
  };

  return (
    <>
      <PageHeader title="Catálogo de produtos" subtitle="Produtos padronizados por código de barras (EAN/GTIN), para comparar o mesmo item entre lojas."
        actions={<Button icon={<Plus size={18} />} onClick={() => setEditing('new')} data-testid="new-product">Novo produto</Button>} />
      <div className="toolbar">
        <div className="search"><Search size={16} /><input placeholder="Buscar por nome, marca ou EAN" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Buscar produto" data-testid="product-search" /></div>
        <Select value={categoryId} onChange={(e) => setCategoryId(e.target.value)} aria-label="Categoria">
          <option value="">Todas as categorias</option>
          {categories.data?.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </Select>
        <Select value={status} onChange={(e) => setStatus(e.target.value)} aria-label="Status">
          <option value="Active">Ativos</option><option value="Inactive">Inativos</option><option value="">Todos</option>
        </Select>
      </div>
      <Card>
        {loading && !data ? <Spinner /> : error ? <ErrorState error={error} onRetry={reload} /> : !data?.items.length ? (
          <EmptyState title="Nenhum produto encontrado" hint={term ? 'Revise o termo ou pesquise pelo código de barras (EAN).' : 'Cadastre o primeiro produto.'} />
        ) : (
          <>
            <div className="table-wrap">
              <table className="table" data-testid="product-table">
                <thead><tr><th>Produto</th><th>Marca</th><th>Embalagem</th><th>Categoria</th><th>EAN</th><th>Status</th><th /></tr></thead>
                <tbody>
                  {data.items.map((p) => (
                    <tr key={p.id} className={p.status === 'Inactive' ? 'is-muted' : ''}>
                      <td><strong>{p.name}</strong>{p.description && <div className="muted small">{p.description}</div>}</td>
                      <td>{p.brand}</td>
                      <td>{p.packaging}</td>
                      <td><Badge tone="blue">{p.categoryName}</Badge></td>
                      <td className="mono"><Barcode size={14} /> {p.ean}</td>
                      <td><Badge tone={p.status === 'Active' ? 'green' : 'gray'}>{p.status === 'Active' ? 'Ativo' : 'Inativo'}</Badge></td>
                      <td className="row-actions">
                        <Button variant="ghost" icon={<Pencil size={16} />} onClick={() => setEditing(p)} aria-label={`Editar ${p.name}`} />
                        <Button variant="ghost" icon={<Ban size={16} />} disabled={p.status === 'Inactive'} onClick={() => setToDelete(p)} aria-label={`Inativar ${p.name}`} />
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <p className="muted small table-foot">{data.totalItems} produto(s)</p>
          </>
        )}
      </Card>
      {editing && <ProductForm product={editing === 'new' ? undefined : editing} categories={categories.data ?? []} onClose={() => setEditing(null)} onSaved={reload} />}
      <ConfirmDialog open={!!toDelete} title="Inativar produto" loading={busy} confirmLabel="Inativar" onClose={() => setToDelete(null)} onConfirm={remove}
        message={<>O produto <strong>{toDelete?.name}</strong> deixará de aparecer nas buscas e comparações. O histórico de preços é preservado.</>} />
    </>
  );
}

function ProductForm({ product, categories, onClose, onSaved }: { product?: Product; categories: { id: string; name: string }[]; onClose: () => void; onSaved: () => void }) {
  const [form, setForm] = useState({
    name: product?.name ?? '', brand: product?.brand ?? '', ean: product?.ean ?? '', categoryId: product?.categoryId ?? categories[0]?.id ?? '',
    packageSize: product?.packageSize?.toString() ?? '', packageUnit: product?.packageUnit ?? ('un' as PackageUnit), description: product?.description ?? '', status: product?.status ?? 'Active',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const toast = useToast();
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => setForm({ ...form, [k]: e.target.value });

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const v: Record<string, string> = {};
    if (form.name.trim().length < 2) v.name = 'Informe o nome do produto.';
    if (!form.brand.trim()) v.brand = 'Informe a marca.';
    if (!validators.gtin(form.ean.trim())) v.ean = 'EAN/GTIN inválido (8, 12, 13 ou 14 dígitos com dígito verificador).';
    const size = Number(form.packageSize.replace(',', '.'));
    if (!(size > 0)) v.packageSize = 'Tamanho deve ser maior que zero.';
    if (!form.categoryId) v.categoryId = 'Selecione a categoria.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setSaving(true);
    const payload: ProductInput = { ...form, ean: form.ean.trim(), packageSize: size, description: form.description || null, status: form.status as Product['status'] };
    try {
      if (product) await productsApi.update(product.id, payload); else await productsApi.create(payload);
      toast.success(product ? 'Produto atualizado.' : `Produto ${form.name} cadastrado.`);
      onSaved();
      onClose();
    } catch (err) {
      if (err instanceof ApiError) setErrors(err.fieldErrors);
      toast.error((err as Error).message);
    } finally { setSaving(false); }
  };

  return (
    <Modal open title={product ? 'Editar produto' : 'Novo produto'} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button form="product-form" type="submit" loading={saving} data-testid="save-product">Salvar</Button></>}>
      <form id="product-form" className="form-grid" onSubmit={submit} noValidate>
        <Field label="Nome" error={errors.name} className="span-2"><Input name="name" value={form.name} onChange={set('name')} placeholder="Ex.: Arroz Branco Tipo 1" autoFocus /></Field>
        <Field label="Marca" error={errors.brand}><Input name="brand" value={form.brand} onChange={set('brand')} /></Field>
        <Field label="EAN / GTIN" error={errors.ean}><Input name="ean" inputMode="numeric" value={form.ean} onChange={set('ean')} placeholder="7891234567895" /></Field>
        <Field label="Categoria" error={errors.categoryId}>
          <Select name="categoryId" value={form.categoryId} onChange={set('categoryId')}>{categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}</Select>
        </Field>
        <div className="form-row">
          <Field label="Embalagem" error={errors.packageSize}><Input name="packageSize" inputMode="decimal" value={form.packageSize} onChange={set('packageSize')} placeholder="5" /></Field>
          <Field label="Unidade"><Select name="packageUnit" value={form.packageUnit} onChange={set('packageUnit')}>{units.map((u) => <option key={u}>{u}</option>)}</Select></Field>
        </div>
        <Field label="Descrição" className="span-2"><textarea className="input" name="description" rows={2} value={form.description} onChange={set('description')} /></Field>
        {product && <Field label="Status"><Select name="status" value={form.status} onChange={set('status')}><option value="Active">Ativo</option><option value="Inactive">Inativo</option></Select></Field>}
      </form>
    </Modal>
  );
}
