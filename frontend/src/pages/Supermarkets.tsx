import { useState } from 'react';
import { Plus, Pencil, Ban, Store, MapPin, CheckCircle2, PauseCircle, Search } from 'lucide-react';
import { useAsync, useDebounced } from '../hooks/useAsync';
import { supermarketsApi } from '../api/services';
import { ApiError } from '../api/client';
import type { Supermarket, SupermarketInput, Unit, UnitInput, UnitStatus } from '../api/types';
import { Badge, Button, Card, ConfirmDialog, EmptyState, ErrorState, Field, Input, Modal, PageHeader, Spinner } from '../components/ui';
import { useToast } from '../components/Toast';
import { km, validators } from '../utils/format';

const unitStatus: Record<UnitStatus, { label: string; tone: 'green' | 'amber' | 'gray' }> = {
  Active: { label: 'Ativa', tone: 'green' }, PendingApproval: { label: 'Aguardando aprovação', tone: 'amber' }, Inactive: { label: 'Inativa', tone: 'gray' },
};

export default function Supermarkets() {
  const [search, setSearch] = useState('');
  const term = useDebounced(search);
  const { data, error, loading, reload } = useAsync(() => supermarketsApi.list(term), [term]);
  const [editing, setEditing] = useState<Supermarket | 'new' | null>(null);
  const [unitFor, setUnitFor] = useState<{ supermarket: Supermarket; unit?: Unit } | null>(null);
  const [toDeactivate, setToDeactivate] = useState<Supermarket | null>(null);
  const [busy, setBusy] = useState(false);
  const toast = useToast();

  const deactivate = async () => {
    if (!toDeactivate) return;
    setBusy(true);
    try {
      await supermarketsApi.remove(toDeactivate.id);
      toast.success(`${toDeactivate.name} foi inativado.`);
      setToDeactivate(null);
      await reload();
    } catch (e) { toast.error((e as Error).message); } finally { setBusy(false); }
  };

  const changeUnitStatus = async (unit: Unit, status: UnitStatus) => {
    try {
      await supermarketsApi.setUnitStatus(unit.id, status);
      toast.success(status === 'Active' ? `Unidade ${unit.name} aprovada e ativa.` : `Unidade ${unit.name} suspensa.`);
      await reload();
    } catch (e) { toast.error((e as Error).message); }
  };

  return (
    <>
      <PageHeader title="Supermercados" subtitle="Redes parceiras e suas unidades. Unidades só aparecem nas buscas depois de aprovadas."
        actions={<Button icon={<Plus size={18} />} onClick={() => setEditing('new')} data-testid="new-supermarket">Novo supermercado</Button>} />
      <div className="toolbar">
        <div className="search"><Search size={16} /><input placeholder="Buscar por nome ou CNPJ" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Buscar supermercado" /></div>
      </div>
      {loading && !data ? <Spinner /> : error ? <ErrorState error={error} onRetry={reload} /> : !data?.length ? (
        <EmptyState title="Nenhum supermercado encontrado" hint={term ? 'Revise o termo de busca.' : 'Cadastre o primeiro parceiro.'} />
      ) : (
        <div className="stack" data-testid="supermarket-list">
          {data.map((s) => (
            <Card key={s.id} className={s.status === 'Inactive' ? 'is-muted' : ''} testId="supermarket-card"
              title={<><Store size={18} /> {s.name} <Badge tone={s.status === 'Active' ? 'green' : 'gray'}>{s.status === 'Active' ? 'Ativo' : 'Inativo'}</Badge></>}
              actions={
                <div className="row-actions">
                  <Button variant="secondary" icon={<MapPin size={16} />} disabled={s.status === 'Inactive'} onClick={() => setUnitFor({ supermarket: s })}>Unidade</Button>
                  <Button variant="ghost" icon={<Pencil size={16} />} onClick={() => setEditing(s)} aria-label={`Editar ${s.name}`} />
                  <Button variant="ghost" icon={<Ban size={16} />} disabled={s.status === 'Inactive'} onClick={() => setToDeactivate(s)} aria-label={`Inativar ${s.name}`} />
                </div>
              }>
              <p className="muted small">CNPJ {s.cnpj}{s.email && ` · ${s.email}`}{s.phone && ` · ${s.phone}`}</p>
              {s.units.length === 0 ? <p className="muted">Nenhuma unidade cadastrada.</p> : (
                <div className="table-wrap">
                  <table className="table">
                    <thead><tr><th>Unidade</th><th>Endereço</th><th>Coordenadas</th><th>Horário</th><th>Status</th><th /></tr></thead>
                    <tbody>
                      {s.units.map((u) => (
                        <tr key={u.id}>
                          <td><strong>{u.name}</strong></td>
                          <td>{u.address}<div className="muted small">{u.city}/{u.state} · CEP {u.zipCode.replace(/(\d{5})(\d{3})/, '$1-$2')}</div></td>
                          <td className="small">{u.latitude != null ? `${u.latitude.toFixed(4)}, ${u.longitude!.toFixed(4)}` : <Badge tone="red">sem coordenadas</Badge>}</td>
                          <td className="small">{u.openingHours ?? '—'}</td>
                          <td><Badge tone={unitStatus[u.status].tone}>{unitStatus[u.status].label}</Badge></td>
                          <td className="row-actions">
                            {u.status !== 'Active' && s.status === 'Active' && <Button variant="secondary" icon={<CheckCircle2 size={16} />} onClick={() => changeUnitStatus(u, 'Active')}>Aprovar</Button>}
                            {u.status === 'Active' && <Button variant="ghost" icon={<PauseCircle size={16} />} onClick={() => changeUnitStatus(u, 'Inactive')} aria-label={`Suspender ${u.name}`} />}
                            <Button variant="ghost" icon={<Pencil size={16} />} onClick={() => setUnitFor({ supermarket: s, unit: u })} aria-label={`Editar ${u.name}`} />
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </Card>
          ))}
        </div>
      )}
      {editing && <SupermarketForm supermarket={editing === 'new' ? undefined : editing} onClose={() => setEditing(null)} onSaved={reload} />}
      {unitFor && <UnitForm {...unitFor} onClose={() => setUnitFor(null)} onSaved={reload} />}
      <ConfirmDialog open={!!toDeactivate} title="Inativar supermercado" loading={busy} confirmLabel="Inativar" onClose={() => setToDeactivate(null)} onConfirm={deactivate}
        message={<>O supermercado <strong>{toDeactivate?.name}</strong> e todas as suas unidades sairão das buscas e comparações. O histórico é preservado (exclusão lógica).</>} />
    </>
  );
}

function SupermarketForm({ supermarket, onClose, onSaved }: { supermarket?: Supermarket; onClose: () => void; onSaved: () => void }) {
  const [form, setForm] = useState<SupermarketInput>({
    name: supermarket?.name ?? '', cnpj: supermarket?.cnpj ?? '', email: supermarket?.email ?? '', phone: supermarket?.phone ?? '', status: supermarket?.status ?? 'Active',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const toast = useToast();
  const set = (k: keyof SupermarketInput) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => setForm({ ...form, [k]: e.target.value });

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const v: Record<string, string> = {};
    if (form.name.trim().length < 2) v.name = 'Informe o nome (mínimo 2 caracteres).';
    if (!validators.cnpj(form.cnpj)) v.cnpj = 'CNPJ inválido.';
    if (form.email && !/^\S+@\S+\.\S+$/.test(form.email)) v.email = 'E-mail inválido.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setSaving(true);
    try {
      const payload = { ...form, email: form.email || null, phone: form.phone || null };
      if (supermarket) await supermarketsApi.update(supermarket.id, payload); else await supermarketsApi.create(payload);
      toast.success(supermarket ? 'Supermercado atualizado.' : `Supermercado ${form.name} cadastrado.`);
      onSaved();
      onClose();
    } catch (err) {
      if (err instanceof ApiError) setErrors(err.fieldErrors);
      toast.error((err as Error).message);
    } finally { setSaving(false); }
  };

  return (
    <Modal open title={supermarket ? 'Editar supermercado' : 'Novo supermercado'} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button form="supermarket-form" type="submit" loading={saving} data-testid="save-supermarket">Salvar</Button></>}>
      <form id="supermarket-form" className="form-grid" onSubmit={submit} noValidate>
        <Field label="Nome" error={errors.name} className="span-2"><Input name="name" value={form.name} onChange={set('name')} placeholder="Ex.: Mercado Bom Preço" autoFocus /></Field>
        <Field label="CNPJ" error={errors.cnpj} hint="Dígitos verificadores são validados"><Input name="cnpj" value={form.cnpj} onChange={set('cnpj')} placeholder="00.000.000/0000-00" /></Field>
        <Field label="Telefone" error={errors.phone}><Input name="phone" value={form.phone ?? ''} onChange={set('phone')} placeholder="(11) 0000-0000" /></Field>
        <Field label="E-mail" error={errors.email} className="span-2"><Input name="email" type="email" value={form.email ?? ''} onChange={set('email')} placeholder="contato@mercado.com.br" /></Field>
        {supermarket && (
          <Field label="Status"><select className="input" name="status" value={form.status} onChange={set('status')}><option value="Active">Ativo</option><option value="Inactive">Inativo</option></select></Field>
        )}
      </form>
    </Modal>
  );
}

function UnitForm({ supermarket, unit, onClose, onSaved }: { supermarket: Supermarket; unit?: Unit; onClose: () => void; onSaved: () => void }) {
  const [form, setForm] = useState({
    name: unit?.name ?? '', address: unit?.address ?? '', city: unit?.city ?? 'São Paulo', state: unit?.state ?? 'SP', zipCode: unit?.zipCode ?? '',
    latitude: unit?.latitude?.toString() ?? '', longitude: unit?.longitude?.toString() ?? '', openingHours: unit?.openingHours ?? '',
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const toast = useToast();
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [k]: e.target.value });

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const v: Record<string, string> = {};
    if (form.name.trim().length < 2) v.name = 'Informe o nome da unidade.';
    if (form.address.trim().length < 5) v.address = 'Informe o endereço.';
    if (form.zipCode.replace(/\D/g, '').length !== 8) v.zipCode = 'CEP deve ter 8 dígitos.';
    if (form.state.trim().length !== 2) v.state = 'UF com 2 letras.';
    const lat = form.latitude ? Number(form.latitude.replace(',', '.')) : null;
    const lng = form.longitude ? Number(form.longitude.replace(',', '.')) : null;
    if ((lat === null) !== (lng === null) || (lat !== null && (Number.isNaN(lat) || lat < -90 || lat > 90))) v.latitude = 'Latitude inválida.';
    if (lng !== null && (Number.isNaN(lng) || lng < -180 || lng > 180)) v.longitude = 'Longitude inválida.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setSaving(true);
    const payload: UnitInput = { ...form, latitude: lat, longitude: lng, openingHours: form.openingHours || null };
    try {
      if (unit) await supermarketsApi.updateUnit(unit.id, payload); else await supermarketsApi.addUnit(supermarket.id, payload);
      toast.success(unit ? 'Unidade atualizada.' : 'Unidade cadastrada. Aprove-a para que apareça nas buscas.');
      onSaved();
      onClose();
    } catch (err) {
      if (err instanceof ApiError) setErrors(err.fieldErrors);
      toast.error((err as Error).message);
    } finally { setSaving(false); }
  };

  return (
    <Modal open wide title={`${unit ? 'Editar' : 'Nova'} unidade — ${supermarket.name}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button form="unit-form" type="submit" loading={saving} data-testid="save-unit">Salvar unidade</Button></>}>
      <form id="unit-form" className="form-grid" onSubmit={submit} noValidate>
        <Field label="Nome da unidade" error={errors.name} className="span-2"><Input name="unitName" value={form.name} onChange={set('name')} placeholder="Ex.: Bom Preço Paulista" autoFocus /></Field>
        <Field label="Endereço" error={errors.address} className="span-2"><Input name="address" value={form.address} onChange={set('address')} placeholder="Rua, número - bairro" /></Field>
        <Field label="Cidade" error={errors.city}><Input name="city" value={form.city} onChange={set('city')} /></Field>
        <div className="form-row">
          <Field label="UF" error={errors.state}><Input name="state" maxLength={2} value={form.state} onChange={set('state')} /></Field>
          <Field label="CEP" error={errors.zipCode}><Input name="zipCode" value={form.zipCode} onChange={set('zipCode')} placeholder="00000-000" /></Field>
        </div>
        <Field label="Latitude" error={errors.latitude} hint="Ex.: -23.5629"><Input name="latitude" inputMode="decimal" value={form.latitude} onChange={set('latitude')} /></Field>
        <Field label="Longitude" error={errors.longitude} hint="Ex.: -46.6544"><Input name="longitude" inputMode="decimal" value={form.longitude} onChange={set('longitude')} /></Field>
        <Field label="Horário de funcionamento" className="span-2"><Input name="openingHours" value={form.openingHours} onChange={set('openingHours')} placeholder="Seg-Sáb 7h-22h" /></Field>
        <p className="muted small span-2">Sem coordenadas válidas, a unidade não pode ser ativada (US09). {unit?.distanceKm != null && `Distância: ${km(unit.distanceKm)}`}</p>
      </form>
    </Modal>
  );
}
