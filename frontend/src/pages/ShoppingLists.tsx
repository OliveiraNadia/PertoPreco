import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Plus, Trash2, Minus, ListChecks, Scale, Search, Settings2, PackagePlus } from 'lucide-react';
import { useAsync, useDebounced } from '../hooks/useAsync';
import { listsApi, productsApi } from '../api/services';
import { ApiError } from '../api/client';
import type { ShoppingList } from '../api/types';
import { Badge, Button, Card, ConfirmDialog, EmptyState, ErrorState, Field, Input, Modal, PageHeader, Select, Spinner } from '../components/ui';
import { useToast } from '../components/Toast';
import { locationPresets } from '../utils/locations';
import { km } from '../utils/format';

export default function ShoppingLists() {
  const [params, setParams] = useSearchParams();
  const lists = useAsync(() => listsApi.list(), []);
  const selectedId = params.get('id') ?? lists.data?.[0]?.id;
  const [editing, setEditing] = useState<ShoppingList | 'new' | null>(null);
  const [toDelete, setToDelete] = useState<ShoppingList | null>(null);
  const toast = useToast();

  const select = (id: string) => setParams({ id });
  const removeList = async () => {
    if (!toDelete) return;
    try {
      await listsApi.remove(toDelete.id);
      toast.success(`Lista "${toDelete.name}" excluída.`);
      setToDelete(null);
      setParams({});
      await lists.reload();
    } catch (e) { toast.error((e as Error).message); }
  };

  return (
    <>
      <PageHeader title="Listas de compras" subtitle="Monte sua lista com quantidades e compare o total entre os supermercados próximos."
        actions={<Button icon={<Plus size={18} />} onClick={() => setEditing('new')} data-testid="new-list">Nova lista</Button>} />
      {lists.loading && !lists.data ? <Spinner /> : lists.error ? <ErrorState error={lists.error} onRetry={lists.reload} /> : !lists.data?.length ? (
        <EmptyState title="Você ainda não tem listas" hint="Crie uma lista para começar." action={<Button icon={<Plus size={16} />} onClick={() => setEditing('new')}>Criar lista</Button>} />
      ) : (
        <div className="lists-layout">
          <nav className="list-picker" aria-label="Listas">
            {lists.data.map((l) => (
              <button key={l.id} className={`list-pick ${l.id === selectedId ? 'active' : ''}`} onClick={() => select(l.id)} data-testid="list-pick">
                <ListChecks size={18} />
                <span><strong>{l.name}</strong><small>{l.itemsCount} itens · {l.totalQuantity} un.</small></span>
              </button>
            ))}
          </nav>
          {selectedId && <ListDetail key={selectedId} id={selectedId} onChanged={lists.reload} onEdit={setEditing} onDelete={setToDelete} />}
        </div>
      )}
      {editing && <ListForm list={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)}
        onSaved={async (l) => { await lists.reload(); select(l.id); }} />}
      <ConfirmDialog open={!!toDelete} title="Excluir lista" confirmLabel="Excluir" onClose={() => setToDelete(null)} onConfirm={removeList}
        message={<>Excluir a lista <strong>{toDelete?.name}</strong> e todos os seus itens?</>} />
    </>
  );
}

function ListDetail({ id, onChanged, onEdit, onDelete }: { id: string; onChanged: () => void; onEdit: (l: ShoppingList) => void; onDelete: (l: ShoppingList) => void }) {
  const { data: list, error, loading, reload, setData } = useAsync(() => listsApi.get(id), [id]);
  const [search, setSearch] = useState('');
  const term = useDebounced(search, 250);
  const [busyItem, setBusyItem] = useState<string | null>(null);
  const toast = useToast();
  const results = useAsync(() => (term.trim().length >= 2 ? productsApi.list({ search: term, status: 'Active', pageSize: 8 }) : Promise.resolve(null)), [term]);

  const run = async (key: string, action: () => Promise<ShoppingList | void>, success?: string) => {
    setBusyItem(key);
    try {
      const updated = await action();
      if (updated) setData(updated); else await reload();
      if (success) toast.success(success);
      onChanged();
    } catch (e) { toast.error((e as Error).message); } finally { setBusyItem(null); }
  };

  if (loading && !list) return <Spinner />;
  if (error || !list) return <ErrorState error={error ?? new Error('Lista não encontrada')} onRetry={reload} />;

  return (
    <div className="stack">
      <Card title={<><ListChecks size={18} /> {list.name}</>} testId="list-detail"
        actions={<div className="row-actions">
          <Link to={`/comparador?list=${list.id}`} className="btn btn-primary" data-testid="compare-list"><Scale size={16} /> Comparar preços</Link>
          <Button variant="ghost" icon={<Settings2 size={16} />} onClick={() => onEdit(list)} aria-label="Configurar lista" />
          <Button variant="ghost" icon={<Trash2 size={16} />} onClick={() => onDelete(list)} aria-label="Excluir lista" />
        </div>}>
        <p className="muted small">
          {list.ownerName && <>{list.ownerName} · </>}Raio de busca {km(list.radiusKm)} · {list.latitude != null ? 'localização definida' : <Badge tone="amber">sem localização</Badge>}
        </p>
        <div className="product-search">
          <div className="search"><Search size={16} /><input placeholder="Adicionar produto: digite nome, marca ou EAN" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Adicionar produto" data-testid="add-product-search" /></div>
          {term.trim().length >= 2 && (
            <div className="search-results" data-testid="search-results">
              {results.loading ? <Spinner label="Buscando…" /> : !results.data?.items.length ? (
                <div className="muted small pad">Nenhum produto encontrado. Revise o termo ou pesquise pelo código de barras.</div>
              ) : results.data.items.map((p) => (
                <button key={p.id} className="result" disabled={busyItem === p.id} data-testid="search-result"
                  onClick={() => run(p.id, () => listsApi.addItem(list.id, p.id, 1), `${p.name} adicionado à lista.`).then(() => setSearch(''))}>
                  <PackagePlus size={16} /> <span><strong>{p.name}</strong> <span className="muted">{p.brand} · {p.packaging}</span></span>
                </button>
              ))}
            </div>
          )}
        </div>
        {list.items.length === 0 ? <EmptyState title="Lista vazia" hint="Pesquise produtos acima para adicioná-los." /> : (
          <div className="table-wrap">
            <table className="table" data-testid="list-items">
              <thead><tr><th>Produto</th><th>Embalagem</th><th className="num">Quantidade</th><th /></tr></thead>
              <tbody>
                {list.items.map((i) => (
                  <tr key={i.id} data-testid="list-item">
                    <td><strong>{i.productName}</strong> {!i.productActive && <Badge tone="gray">indisponível</Badge>}<div className="muted small">{i.brand}</div></td>
                    <td>{i.packaging}</td>
                    <td className="num">
                      <div className="stepper">
                        <button aria-label={`Diminuir ${i.productName}`} disabled={i.quantity <= 1 || busyItem === i.id} onClick={() => run(i.id, () => listsApi.updateItem(list.id, i.id, i.quantity - 1))}><Minus size={14} /></button>
                        <span data-testid="item-quantity">{i.quantity}</span>
                        <button aria-label={`Aumentar ${i.productName}`} disabled={i.quantity >= 99 || busyItem === i.id} onClick={() => run(i.id, () => listsApi.updateItem(list.id, i.id, i.quantity + 1))}><Plus size={14} /></button>
                      </div>
                    </td>
                    <td className="row-actions"><Button variant="ghost" icon={<Trash2 size={16} />} aria-label={`Remover ${i.productName}`}
                      onClick={() => run(i.id, () => listsApi.removeItem(list.id, i.id), `${i.productName} removido.`)} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <p className="muted small table-foot">{list.itemsCount} de 50 itens · {list.totalQuantity} unidades</p>
      </Card>
    </div>
  );
}

function ListForm({ list, onClose, onSaved }: { list?: ShoppingList; onClose: () => void; onSaved: (l: ShoppingList) => void }) {
  const initialPreset = locationPresets.find((p) => p.latitude === list?.latitude && p.longitude === list?.longitude)?.id ?? (list ? 'custom' : 'paulista');
  const [form, setForm] = useState({
    name: list?.name ?? '', ownerName: list?.ownerName ?? '', radiusKm: list?.radiusKm ?? 5, preset: initialPreset,
    latitude: list?.latitude?.toString() ?? '', longitude: list?.longitude?.toString() ?? '',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const toast = useToast();
  useEffect(() => {
    const p = locationPresets.find((x) => x.id === form.preset);
    if (p) setForm((f) => ({ ...f, latitude: String(p.latitude), longitude: String(p.longitude) }));
  }, [form.preset]);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const v: Record<string, string> = {};
    if (form.name.trim().length < 2) v.name = 'Informe o nome da lista.';
    if (form.radiusKm < 1 || form.radiusKm > 20) v.radiusKm = 'O raio deve estar entre 1 e 20 km.';
    const lat = form.latitude ? Number(form.latitude) : null;
    const lng = form.longitude ? Number(form.longitude) : null;
    setErrors(v);
    if (Object.keys(v).length) return;
    setSaving(true);
    try {
      const payload = { name: form.name, ownerName: form.ownerName || null, latitude: lat, longitude: lng, radiusKm: form.radiusKm };
      const saved = list ? await listsApi.update(list.id, payload) : await listsApi.create(payload);
      toast.success(list ? 'Lista atualizada.' : `Lista "${saved.name}" criada.`);
      onSaved(saved);
      onClose();
    } catch (err) {
      if (err instanceof ApiError) setErrors(err.fieldErrors);
      toast.error((err as Error).message);
    } finally { setSaving(false); }
  };

  return (
    <Modal open title={list ? 'Configurar lista' : 'Nova lista de compras'} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button form="list-form" type="submit" loading={saving} data-testid="save-list">Salvar</Button></>}>
      <form id="list-form" className="form-grid" onSubmit={submit} noValidate>
        <Field label="Nome da lista" error={errors.name} className="span-2"><Input name="listName" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="Ex.: Compra da semana" autoFocus /></Field>
        <Field label="Responsável" className="span-2"><Input name="ownerName" value={form.ownerName} onChange={(e) => setForm({ ...form, ownerName: e.target.value })} /></Field>
        <Field label="Localização" className="span-2">
          <Select value={form.preset} onChange={(e) => setForm({ ...form, preset: e.target.value })}>
            {locationPresets.map((p) => <option key={p.id} value={p.id}>{p.label}</option>)}
            <option value="custom">Coordenadas manuais</option>
          </Select>
        </Field>
        {form.preset === 'custom' && <>
          <Field label="Latitude"><Input value={form.latitude} onChange={(e) => setForm({ ...form, latitude: e.target.value })} /></Field>
          <Field label="Longitude"><Input value={form.longitude} onChange={(e) => setForm({ ...form, longitude: e.target.value })} /></Field>
        </>}
        <Field label={`Raio de busca: ${form.radiusKm} km`} error={errors.radiusKm} className="span-2" hint="Entre 1 e 20 km (padrão 5 km)">
          <input type="range" min={1} max={20} step={1} value={form.radiusKm} onChange={(e) => setForm({ ...form, radiusKm: Number(e.target.value) })} aria-label="Raio de busca" />
        </Field>
      </form>
    </Modal>
  );
}
