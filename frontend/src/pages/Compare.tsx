import { useEffect, useMemo, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { Crosshair, MapPin, Medal, PiggyBank, Ruler, Scale, Store, Trophy, AlertCircle, Flame } from 'lucide-react';
import { useAsync, useDebounced } from '../hooks/useAsync';
import { listsApi } from '../api/services';
import type { ComparisonSort, ItemPriceStatus, StoreResult } from '../api/types';
import { Badge, Button, Card, EmptyState, ErrorState, Field, Input, PageHeader, Select, Spinner } from '../components/ui';
import { useToast } from '../components/Toast';
import { km, money, pct } from '../utils/format';
import { locationPresets } from '../utils/locations';

const sorts: { value: ComparisonSort; label: string; icon: typeof Trophy }[] = [
  { value: 'Total', label: 'Menor total', icon: PiggyBank },
  { value: 'Distance', label: 'Menor distância', icon: Ruler },
  { value: 'CostBenefit', label: 'Custo-benefício', icon: Scale },
];
const itemStatus: Record<ItemPriceStatus, string> = { Available: '', Missing: 'sem preço', Expired: 'desatualizado', UnderReview: 'em revisão' };

export default function Compare() {
  const [params, setParams] = useSearchParams();
  const lists = useAsync(() => listsApi.list(), []);
  const listId = params.get('list') ?? lists.data?.[0]?.id ?? '';
  const list = lists.data?.find((l) => l.id === listId);
  const [preset, setPreset] = useState('list');
  const [coords, setCoords] = useState<{ latitude: string; longitude: string }>({ latitude: '', longitude: '' });
  const [radius, setRadius] = useState(5);
  const [sortBy, setSortBy] = useState<ComparisonSort>('Total');
  const debouncedRadius = useDebounced(radius, 350);
  const toast = useToast();

  useEffect(() => {
    if (list) setRadius(list.radiusKm);
  }, [list?.id]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    // A list without a saved location falls back to the first reference point shown in the selector.
    if (preset === 'list' && list && list.latitude == null) { setPreset(locationPresets[0].id); return; }
    const p = locationPresets.find((x) => x.id === preset);
    if (p) setCoords({ latitude: String(p.latitude), longitude: String(p.longitude) });
    if (preset === 'list' && list?.latitude != null) setCoords({ latitude: String(list.latitude), longitude: String(list.longitude) });
  }, [preset, list?.id]); // eslint-disable-line react-hooks/exhaustive-deps

  const lat = Number(coords.latitude);
  const lng = Number(coords.longitude);
  const validCoords = coords.latitude !== '' && coords.longitude !== '' && !Number.isNaN(lat) && !Number.isNaN(lng);

  const comparison = useAsync(
    () => (listId && validCoords ? listsApi.compare(listId, { latitude: lat, longitude: lng, radiusKm: debouncedRadius, sortBy }) : Promise.resolve(undefined)),
    [listId, lat, lng, validCoords, debouncedRadius, sortBy],
  );

  const useGps = () => {
    if (!navigator.geolocation) return toast.error('Geolocalização não suportada neste navegador. Use um ponto de referência.');
    navigator.geolocation.getCurrentPosition(
      (pos) => { setPreset('custom'); setCoords({ latitude: pos.coords.latitude.toFixed(5), longitude: pos.coords.longitude.toFixed(5) }); },
      () => toast.error('Permissão de localização negada ou indisponível. Use um ponto de referência ou coordenadas.'),
      { timeout: 5000 },
    );
  };

  const data = comparison.data;
  const products = useMemo(() => data?.stores[0]?.items ?? [], [data]);
  const best = data?.stores.find((s) => s.isComplete);

  return (
    <>
      <PageHeader title="Comparador de preços" subtitle="Total da lista por supermercado no raio escolhido, com distância em linha reta e ranking." />
      {lists.loading && !lists.data ? <Spinner /> : lists.error ? <ErrorState error={lists.error} onRetry={lists.reload} /> : !lists.data?.length ? (
        <EmptyState title="Crie uma lista de compras primeiro" action={<Link className="btn btn-primary" to="/listas">Ir para listas</Link>} />
      ) : (
        <>
          <Card className="filters" testId="compare-filters">
            <div className="filters-grid">
              <Field label="Lista">
                <Select value={listId} onChange={(e) => setParams({ list: e.target.value })} data-testid="compare-list-select">
                  {lists.data.map((l) => <option key={l.id} value={l.id}>{l.name} ({l.itemsCount} itens)</option>)}
                </Select>
              </Field>
              <Field label="Sua localização">
                <div className="inline">
                  <Select value={preset} onChange={(e) => setPreset(e.target.value)} data-testid="location-select">
                    {list?.latitude != null && <option value="list">Local salvo na lista</option>}
                    {locationPresets.map((p) => <option key={p.id} value={p.id}>{p.label}</option>)}
                    <option value="custom">Coordenadas / GPS</option>
                  </Select>
                  <Button variant="secondary" icon={<Crosshair size={16} />} onClick={useGps} aria-label="Usar minha localização" type="button" />
                </div>
              </Field>
              {preset === 'custom' && <>
                <Field label="Latitude"><Input value={coords.latitude} onChange={(e) => setCoords({ ...coords, latitude: e.target.value })} /></Field>
                <Field label="Longitude"><Input value={coords.longitude} onChange={(e) => setCoords({ ...coords, longitude: e.target.value })} /></Field>
              </>}
              <Field label={`Raio: ${radius} km`} hint="1 a 20 km">
                <input type="range" min={1} max={20} value={radius} onChange={(e) => setRadius(Number(e.target.value))} aria-label="Raio de busca" data-testid="radius" />
              </Field>
            </div>
            <div className="segmented" role="group" aria-label="Ordenar por">
              {sorts.map(({ value, label, icon: Icon }) => (
                <button key={value} className={sortBy === value ? 'active' : ''} onClick={() => setSortBy(value)} aria-pressed={sortBy === value}><Icon size={16} /> {label}</button>
              ))}
            </div>
          </Card>

          {!validCoords ? <EmptyState title="Informe uma localização válida" hint="Sem coordenadas válidas nenhuma distância é calculada." /> :
            comparison.loading && !data ? <Spinner label="Consultando supermercados e preços…" /> :
            comparison.error ? <ErrorState error={comparison.error} onRetry={comparison.reload} /> : !data ? null : (
              <div className={comparison.loading ? 'is-loading' : ''} data-testid="comparison-result">
                {data.message && (
                  <div className="notice" role="status" data-testid="comparison-message"><AlertCircle size={18} /> {data.message}
                    {data.stores.length === 0 && radius < 20 && <Button variant="secondary" onClick={() => setRadius(Math.min(20, Math.max(radius * 2, 5)))}>Ampliar raio</Button>}
                  </div>
                )}
                {best && (
                  <div className="savings-banner" data-testid="savings-banner">
                    <Trophy size={28} />
                    <div>
                      <span>Melhor opção para "{data.shoppingListName}"</span>
                      <strong>{best.supermarketName} — {best.unitName}: {money(best.total)}</strong>
                      <small>{data.storesInRadius} lojas no raio de {data.radiusKm} km · {km(best.distanceKm)} de você</small>
                    </div>
                    {data.maxSavingsAmount != null && data.maxSavingsAmount > 0 && (
                      <div className="savings-value"><small>Economia de até</small><strong data-testid="max-savings">{money(data.maxSavingsAmount)}</strong><small>{pct(data.maxSavingsPercent)} vs. a loja mais cara</small></div>
                    )}
                  </div>
                )}
                <div className="ranking" data-testid="ranking">
                  {data.stores.map((s) => <StoreCard key={s.unitId} store={s} />)}
                </div>
                {data.stores.length > 0 && (
                  <Card title="Preço por produto" testId="price-matrix">
                    <div className="table-wrap">
                      <table className="table matrix">
                        <thead>
                          <tr><th>Produto</th><th className="num">Qtd.</th>{data.stores.map((s) => <th key={s.unitId} className="num">{s.rank}º {s.unitName}</th>)}</tr>
                        </thead>
                        <tbody>
                          {products.map((p) => {
                            const prices = data.stores.map((s) => s.items.find((i) => i.productId === p.productId)!);
                            const min = Math.min(...prices.filter((x) => x.status === 'Available').map((x) => x.unitPrice!));
                            return (
                              <tr key={p.productId}>
                                <td className="col-product"><strong>{p.productName}</strong> <span className="muted small">{p.packaging}</span></td>
                                <td className="num">{p.quantity}</td>
                                {prices.map((x, i) => (
                                  <td key={i} className={`num ${x.status === 'Available' && x.unitPrice === min ? 'cell-best' : ''}`}>
                                    {x.status === 'Available' ? <>{money(x.unitPrice)}{x.isOffer && <Flame size={12} className="offer-icon" />}</> :
                                      <Badge tone={x.status === 'Expired' ? 'red' : x.status === 'UnderReview' ? 'amber' : 'gray'}>{itemStatus[x.status]}</Badge>}
                                  </td>
                                ))}
                              </tr>
                            );
                          })}
                          <tr className="total-row"><td>Total</td><td />{data.stores.map((s) => <td key={s.unitId} className="num">{money(s.total)}{!s.isComplete && <div className="muted small">{s.availabilityLabel}</div>}</td>)}</tr>
                        </tbody>
                      </table>
                    </div>
                  </Card>
                )}
              </div>
            )}
        </>
      )}
    </>
  );
}

function StoreCard({ store: s }: { store: StoreResult }) {
  const medal = ['gold', 'silver', 'bronze'][s.rank - 1];
  return (
    <article className={`store-card ${s.isHighlighted ? 'highlight' : ''} ${!s.isComplete ? 'incomplete' : ''}`} data-testid="store-card">
      <div className={`rank ${s.isHighlighted ? medal : ''}`}>{s.isHighlighted ? <Medal size={18} /> : null}{s.rank}º</div>
      <div className="store-main">
        <div className="store-title"><Store size={16} /> <strong>{s.supermarketName}</strong> <span className="muted">· {s.unitName}</span></div>
        <div className="muted small"><MapPin size={12} /> {s.address} · <strong>{km(s.distanceKm)}</strong></div>
        <div className="store-badges">
          <Badge tone={s.isComplete ? 'green' : 'amber'}>{s.availabilityLabel}</Badge>
          {s.items.some((i) => i.isOffer) && <Badge tone="orange"><Flame size={12} /> com ofertas</Badge>}
          {s.items.some((i) => i.status === 'Expired') && <Badge tone="red">preço desatualizado</Badge>}
        </div>
      </div>
      <div className="store-total">
        <strong data-testid="store-total">{money(s.total)}</strong>
        {s.savingsAmount != null && s.savingsAmount > 0 && <span className="savings">economiza {money(s.savingsAmount)} ({pct(s.savingsPercent)})</span>}
        {!s.isComplete && <span className="muted small">total parcial</span>}
      </div>
    </article>
  );
}
