import { useState } from 'react';
import { Plus, Pencil, Trash2, History, Check, X, Flame, Info } from 'lucide-react';
import { useAsync } from '../hooks/useAsync';
import { pricesApi } from '../api/services';
import { ApiError } from '../api/client';
import type { Price, PriceInput, PriceValidity, ProductReference, UnitReference } from '../api/types';
import { Badge, Button, Card, ConfirmDialog, EmptyState, ErrorState, Field, Input, Modal, PageHeader, Select, Spinner, type BadgeTone } from '../components/ui';
import { useToast } from '../components/Toast';
import { fmtDate, fmtDateTime, fromLocalInput, money, pct, toLocalInput } from '../utils/format';

const validity: Record<PriceValidity, { label: string; tone: BadgeTone }> = {
  Current: { label: 'Vigente', tone: 'green' }, Scheduled: { label: 'Agendado', tone: 'blue' }, Expired: { label: 'Desatualizado', tone: 'red' },
  UnderReview: { label: 'Em revisão', tone: 'amber' }, Inactive: { label: 'Inativo', tone: 'gray' },
};

export default function Prices() {
  const [productId, setProductId] = useState('');
  const [unitId, setUnitId] = useState('');
  const [offersOnly, setOffersOnly] = useState(false);
  const refs = useAsync(() => Promise.all([pricesApi.productRefs(), pricesApi.unitRefs()]), []);
  const { data, error, loading, reload } = useAsync(() => pricesApi.list({ productId, unitId, offersOnly }), [productId, unitId, offersOnly]);
  const [editing, setEditing] = useState<Price | 'new' | null>(null);
  const [historyOf, setHistoryOf] = useState<Price | null>(null);
  const [toDelete, setToDelete] = useState<Price | null>(null);
  const [busy, setBusy] = useState(false);
  const toast = useToast();
  const [products, units] = refs.data ?? [[], []];

  const review = async (p: Price, approve: boolean) => {
    try {
      await pricesApi.review(p.id, approve);
      toast.success(approve ? 'Preço aprovado e publicado.' : 'Preço rejeitado.');
      await reload();
    } catch (e) { toast.error((e as Error).message); }
  };
  const remove = async () => {
    if (!toDelete) return;
    setBusy(true);
    try {
      await pricesApi.remove(toDelete.id);
      toast.success('Preço inativado (mantido no histórico).');
      setToDelete(null);
      await reload();
    } catch (e) { toast.error((e as Error).message); } finally { setBusy(false); }
  };

  return (
    <>
      <PageHeader title="Preços e ofertas" subtitle="Preços por produto e unidade, com validade. Sem validade informada, o preço vale 7 dias."
        actions={<Button icon={<Plus size={18} />} onClick={() => setEditing('new')} data-testid="new-price">Novo preço</Button>} />
      <div className="toolbar">
        <Select value={productId} onChange={(e) => setProductId(e.target.value)} aria-label="Filtrar por produto">
          <option value="">Todos os produtos</option>
          {products.map((p) => <option key={p.productId} value={p.productId}>{p.name} ({p.packaging})</option>)}
        </Select>
        <Select value={unitId} onChange={(e) => setUnitId(e.target.value)} aria-label="Filtrar por unidade">
          <option value="">Todas as unidades</option>
          {units.map((u) => <option key={u.unitId} value={u.unitId}>{u.supermarketName} — {u.name}</option>)}
        </Select>
        <label className="check"><input type="checkbox" checked={offersOnly} onChange={(e) => setOffersOnly(e.target.checked)} /> Somente ofertas</label>
      </div>
      <Card>
        {loading && !data ? <Spinner /> : error ? <ErrorState error={error} onRetry={reload} /> : !data?.length ? (
          <EmptyState title="Nenhum preço encontrado" hint="Ajuste os filtros ou publique um novo preço." />
        ) : (
          <div className="table-wrap">
            <table className="table" data-testid="price-table">
              <thead><tr><th>Produto</th><th>Supermercado / unidade</th><th className="num">Preço</th><th>Validade</th><th>Situação</th><th /></tr></thead>
              <tbody>
                {data.map((p) => (
                  <tr key={p.id}>
                    <td className="col-product"><strong>{p.productName}</strong><div className="muted small">{p.productBrand} · {p.packaging}</div></td>
                    <td>{p.supermarketName}<div className="muted small">{p.unitName}</div></td>
                    <td className="num">
                      {p.isOffer && <div><s className="muted small">{money(p.regularAmount)}</s></div>}
                      <strong>{money(p.amount)}</strong>
                      {p.isOffer && <div><Badge tone="orange"><Flame size={12} /> {p.offerTitle} -{pct(p.discountPercent)}</Badge>{p.isSponsored && <Badge tone="violet">Patrocinado</Badge>}</div>}
                    </td>
                    <td className="small nowrap" title={`${fmtDateTime(p.validFrom)} até ${fmtDateTime(p.validUntil)}`}>{fmtDate(p.validFrom)} → {fmtDate(p.validUntil)}</td>
                    <td>
                      <Badge tone={validity[p.validity].tone}>{validity[p.validity].label}</Badge>
                      {p.reviewReason && <div className="muted small review-reason" title={p.reviewReason}><Info size={12} /> {p.reviewReason}</div>}
                    </td>
                    <td className="row-actions actions-col">
                      {p.status === 'UnderReview' && <>
                        <Button variant="secondary" icon={<Check size={16} />} onClick={() => review(p, true)} aria-label="Aprovar preço" title="Aprovar" />
                        <Button variant="ghost" icon={<X size={16} />} onClick={() => review(p, false)} aria-label="Rejeitar" />
                      </>}
                      <Button variant="ghost" icon={<History size={16} />} onClick={() => setHistoryOf(p)} aria-label="Histórico" />
                      <Button variant="ghost" icon={<Pencil size={16} />} disabled={p.status === 'Inactive'} onClick={() => setEditing(p)} aria-label="Editar preço" />
                      <Button variant="ghost" icon={<Trash2 size={16} />} disabled={p.status === 'Inactive'} onClick={() => setToDelete(p)} aria-label="Excluir preço" />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      {editing && <PriceForm price={editing === 'new' ? undefined : editing} products={products} units={units} onClose={() => setEditing(null)} onSaved={reload} />}
      {historyOf && <PriceHistoryModal price={historyOf} onClose={() => setHistoryOf(null)} />}
      <ConfirmDialog open={!!toDelete} title="Excluir preço" loading={busy} confirmLabel="Excluir" onClose={() => setToDelete(null)} onConfirm={remove}
        message={<>O preço de <strong>{toDelete?.productName}</strong> em {toDelete?.unitName} sairá das comparações. O registro permanece no histórico (exclusão lógica).</>} />
    </>
  );
}

function PriceForm({ price, products, units, onClose, onSaved }: { price?: Price; products: ProductReference[]; units: UnitReference[]; onClose: () => void; onSaved: () => void }) {
  const [form, setForm] = useState({
    productId: price?.productId ?? '', unitId: price?.unitId ?? '', amount: price?.amount?.toString() ?? '',
    isOffer: price?.isOffer ?? false, regularAmount: price?.regularAmount?.toString() ?? '', offerTitle: price?.offerTitle ?? '',
    isSponsored: price?.isSponsored ?? false, validFrom: toLocalInput(price?.validFrom), validUntil: toLocalInput(price?.validUntil),
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [saving, setSaving] = useState(false);
  const toast = useToast();
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
    setForm({ ...form, [k]: e.target.type === 'checkbox' ? (e.target as HTMLInputElement).checked : e.target.value });
  const num = (s: string) => (s ? Number(s.replace(',', '.')) : null);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const v: Record<string, string> = {};
    const amount = num(form.amount);
    const regular = num(form.regularAmount);
    if (!form.productId) v.productId = 'Selecione o produto.';
    if (!form.unitId) v.unitId = 'Selecione a unidade.';
    if (!(amount && amount > 0)) v.amount = 'O preço deve ser maior que zero.';
    if (form.isOffer && !(regular && amount && regular > amount)) v.regularAmount = 'Na oferta, o preço normal deve ser maior que o promocional.';
    if (form.validFrom && form.validUntil && new Date(form.validUntil) <= new Date(form.validFrom)) v.validUntil = 'A validade final deve ser posterior à inicial.';
    setErrors(v);
    if (Object.keys(v).length) return;
    setSaving(true);
    const payload: PriceInput = {
      productId: form.productId, unitId: form.unitId, amount: amount!, isOffer: form.isOffer, regularAmount: form.isOffer ? regular : null,
      offerTitle: form.isOffer ? form.offerTitle || null : null, isSponsored: form.isOffer && form.isSponsored,
      validFrom: fromLocalInput(form.validFrom), validUntil: fromLocalInput(form.validUntil),
    };
    try {
      const saved = price ? await pricesApi.update(price.id, payload) : await pricesApi.create(payload);
      if (saved.status === 'UnderReview') toast.error(`Preço enviado para revisão: ${saved.reviewReason}`);
      else toast.success(price ? 'Preço atualizado.' : 'Preço publicado.');
      onSaved();
      onClose();
    } catch (err) {
      if (err instanceof ApiError) setErrors(err.fieldErrors);
      toast.error((err as Error).message);
    } finally { setSaving(false); }
  };

  return (
    <Modal open wide title={price ? 'Editar preço' : 'Novo preço'} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button form="price-form" type="submit" loading={saving} data-testid="save-price">Salvar</Button></>}>
      <form id="price-form" className="form-grid" onSubmit={submit} noValidate>
        <Field label="Produto" error={errors.productId} className="span-2" hint="Cópia local do catálogo, sincronizada por eventos">
          <Select name="productId" value={form.productId} onChange={set('productId')} disabled={!!price}>
            <option value="">Selecione…</option>
            {products.map((p) => <option key={p.productId} value={p.productId}>{p.name} — {p.brand} ({p.packaging})</option>)}
          </Select>
        </Field>
        <Field label="Supermercado / unidade" error={errors.unitId} className="span-2">
          <Select name="unitId" value={form.unitId} onChange={set('unitId')} disabled={!!price}>
            <option value="">Selecione…</option>
            {units.map((u) => <option key={u.unitId} value={u.unitId}>{u.supermarketName} — {u.name}</option>)}
          </Select>
        </Field>
        <Field label={form.isOffer ? 'Preço promocional (R$)' : 'Preço (R$)'} error={errors.amount}><Input name="amount" inputMode="decimal" value={form.amount} onChange={set('amount')} placeholder="0,00" /></Field>
        <label className="check align-end"><input type="checkbox" name="isOffer" checked={form.isOffer} onChange={set('isOffer')} /> É uma oferta</label>
        {form.isOffer && <>
          <Field label="Preço normal (R$)" error={errors.regularAmount}><Input name="regularAmount" inputMode="decimal" value={form.regularAmount} onChange={set('regularAmount')} /></Field>
          <Field label="Título da oferta"><Input name="offerTitle" value={form.offerTitle} onChange={set('offerTitle')} placeholder="Oferta da semana" /></Field>
          <label className="check span-2"><input type="checkbox" checked={form.isSponsored} onChange={set('isSponsored')} /> Destaque patrocinado (exibido como "Patrocinado")</label>
        </>}
        <Field label="Válido a partir de" hint="Vazio = agora"><Input type="datetime-local" name="validFrom" value={form.validFrom} onChange={set('validFrom')} /></Field>
        <Field label="Válido até" error={errors.validUntil} hint="Vazio = 7 dias (PR05)"><Input type="datetime-local" name="validUntil" value={form.validUntil} onChange={set('validUntil')} /></Field>
        <p className="muted small span-2"><Info size={12} /> Preços com variação acima de 50% da média dos demais preços do produto ficam "em revisão" e não entram na comparação até a decisão do administrador.</p>
      </form>
    </Modal>
  );
}

function PriceHistoryModal({ price, onClose }: { price: Price; onClose: () => void }) {
  const { data, error, loading, reload } = useAsync(() => pricesApi.history(price.id), [price.id]);
  const label: Record<string, string> = { Created: 'Criado', Updated: 'Alterado', Deactivated: 'Inativado', Approved: 'Aprovado', Rejected: 'Rejeitado' };
  return (
    <Modal open title={`Histórico — ${price.productName} · ${price.unitName}`} onClose={onClose}>
      {loading ? <Spinner /> : error ? <ErrorState error={error} onRetry={reload} /> : (
        <table className="table">
          <thead><tr><th>Quando</th><th>Alteração</th><th className="num">Preço</th><th>Validade</th></tr></thead>
          <tbody>
            {data!.map((h) => (
              <tr key={h.id}><td className="small">{fmtDateTime(h.changedAt)}</td><td>{label[h.changeType] ?? h.changeType}{h.isOffer && ' (oferta)'}</td><td className="num">{money(h.amount)}</td><td className="small">até {fmtDateTime(h.validUntil)}</td></tr>
            ))}
          </tbody>
        </table>
      )}
    </Modal>
  );
}
