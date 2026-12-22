import { Link } from 'react-router-dom';
import { Store, Package, Tags, ListChecks, Scale, Flame, Activity, MapPin, BellRing } from 'lucide-react';
import { useAsync } from '../hooks/useAsync';
import { listsApi, notificationsApi, pricesApi, productsApi, supermarketsApi } from '../api/services';
import { Badge, Card, EmptyState, ErrorState, Spinner, StatCard } from '../components/ui';
import { fmtDate, fmtDateTime, money, pct } from '../utils/format';

export default function Dashboard() {
  const { data, error, loading, reload } = useAsync(async () => {
    const [products, supermarkets, prices, offers, lists] = await Promise.all([
      productsApi.list({ status: 'Active', pageSize: 1 }),
      supermarketsApi.list(),
      pricesApi.list({ onlyCurrent: true }),
      pricesApi.offers(),
      listsApi.list(),
    ]);
    return { products, supermarkets, prices, offers, lists };
  });
  const activity = useAsync(() => Promise.all([notificationsApi.list(8), notificationsApi.status()]), []);

  if (loading) return <Spinner />;
  if (error || !data) return <ErrorState error={error!} onRetry={reload} />;

  const activeSupermarkets = data.supermarkets.filter((s) => s.status === 'Active');
  const activeUnits = activeSupermarkets.reduce((sum, s) => sum + s.activeUnitsCount, 0);

  return (
    <>
      <section className="hero">
        <div>
          <span className="eyebrow"><MapPin size={14} /> Região piloto · São Paulo</span>
          <h1>Compare o total da sua lista nos supermercados perto de você</h1>
          <p>Preços publicados pelos parceiros, com validade, cruzados com a distância em linha reta até cada loja.</p>
          <div className="hero-actions">
            <Link to="/comparador" className="btn btn-accent"><Scale size={18} /> Comparar minha lista</Link>
            <Link to="/listas" className="btn btn-on-dark"><ListChecks size={18} /> Montar lista</Link>
          </div>
        </div>
      </section>

      <div className="stats-grid">
        <StatCard testId="stat-products" label="Produtos ativos" value={data.products.totalItems} icon={<Package size={20} />} tone="green" />
        <StatCard testId="stat-supermarkets" label="Supermercados parceiros" value={activeSupermarkets.length} hint={`${activeUnits} unidades ativas`} icon={<Store size={20} />} tone="blue" />
        <StatCard testId="stat-prices" label="Preços vigentes" value={data.prices.length} icon={<Tags size={20} />} tone="violet" />
        <StatCard testId="stat-offers" label="Ofertas ativas" value={data.offers.length} icon={<Flame size={20} />} tone="orange" />
        <StatCard testId="stat-lists" label="Listas de compras" value={data.lists.length} icon={<ListChecks size={20} />} tone="amber" />
      </div>

      <div className="quick-grid">
        {[
          { to: '/supermercados', icon: Store, title: 'Supermercados', text: 'Cadastre redes e aprove unidades' },
          { to: '/produtos', icon: Package, title: 'Catálogo', text: 'Produtos por EAN, marca e categoria' },
          { to: '/precos', icon: Tags, title: 'Preços e ofertas', text: 'Publique preços com validade' },
          { to: '/comparador', icon: Scale, title: 'Comparador', text: 'Ranking por total e distância' },
        ].map(({ to, icon: Icon, title, text }) => (
          <Link key={to} to={to} className="quick-card"><Icon size={22} /><strong>{title}</strong><span>{text}</span></Link>
        ))}
      </div>

      <div className="two-col">
        <Card title={<><Flame size={18} /> Ofertas vigentes</>} testId="offers-card">
          {data.offers.length === 0 ? <EmptyState title="Nenhuma oferta vigente" /> : (
            <ul className="offer-list">
              {data.offers.slice(0, 6).map((o) => (
                <li key={o.id}>
                  <div>
                    <strong>{o.productName}</strong> <span className="muted">{o.packaging}</span>
                    <div className="muted small">{o.supermarketName} · {o.unitName} · até {fmtDate(o.validUntil)}</div>
                  </div>
                  <div className="offer-price">
                    {o.isSponsored && <Badge tone="violet">Patrocinado</Badge>}
                    <s className="muted small">{money(o.regularAmount)}</s>
                    <strong>{money(o.amount)}</strong>
                    <Badge tone="orange">-{pct(o.discountPercent)}</Badge>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Card>
        <Card title={<><Activity size={18} /> Eventos recentes</>} testId="activity-card"
          actions={activity.data && <Badge tone={activity.data[1].teamsConfigured ? 'green' : 'amber'}><BellRing size={12} /> Teams {activity.data[1].teamsConfigured ? 'configurado' : 'não configurado'}</Badge>}>
          {activity.loading ? <Spinner /> : activity.error ? <ErrorState error={activity.error} onRetry={activity.reload} /> :
            activity.data![0].length === 0 ? <EmptyState title="Nenhum evento processado ainda" hint="Cadastre um produto ou preço para gerar eventos." /> : (
              <ul className="event-list">
                {activity.data![0].map((e) => (
                  <li key={e.eventId + e.at}>
                    <Badge tone={e.status === 'Sent' ? 'green' : e.status === 'Failed' ? 'red' : 'gray'}>{e.status === 'Sent' ? 'Enviado' : e.status === 'Failed' ? 'Falhou' : 'Registrado'}</Badge>
                    <div><strong>{e.eventType}</strong><div className="muted small">{e.description}</div></div>
                    <span className="muted small nowrap">{fmtDateTime(e.at)}</span>
                  </li>
                ))}
              </ul>
            )}
        </Card>
      </div>
    </>
  );
}
