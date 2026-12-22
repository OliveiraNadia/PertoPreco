import { useState, type ReactNode } from 'react';
import { NavLink, useLocation } from 'react-router-dom';
import { LayoutDashboard, Store, Package, Tags, ListChecks, Scale, Menu, X, MapPin } from 'lucide-react';

const nav = [
  { to: '/', label: 'Dashboard', icon: LayoutDashboard, end: true },
  { to: '/supermercados', label: 'Supermercados', icon: Store },
  { to: '/produtos', label: 'Produtos', icon: Package },
  { to: '/precos', label: 'Preços e ofertas', icon: Tags },
  { to: '/listas', label: 'Listas de compras', icon: ListChecks },
  { to: '/comparador', label: 'Comparador', icon: Scale },
];

export function Logo() {
  return (
    <div className="logo">
      <div className="logo-mark"><MapPin size={20} strokeWidth={2.5} /></div>
      <div>
        <div className="logo-name">Perto<span>Preço</span></div>
        <div className="logo-tag">O menor preço, perto de você</div>
      </div>
    </div>
  );
}

export function Layout({ children }: { children: ReactNode }) {
  const [open, setOpen] = useState(false);
  const location = useLocation();
  const current = nav.find((n) => (n.end ? location.pathname === n.to : location.pathname.startsWith(n.to)));

  return (
    <div className="shell">
      <aside className={`sidebar ${open ? 'open' : ''}`}>
        <Logo />
        <nav aria-label="Navegação principal">
          {nav.map(({ to, label, icon: Icon, end }) => (
            <NavLink key={to} to={to} end={end} onClick={() => setOpen(false)} className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
              <Icon size={18} /> {label}
            </NavLink>
          ))}
        </nav>
        <div className="sidebar-foot">Startup One · FIAP<br />Nádia e Letícia</div>
      </aside>
      {open && <div className="scrim" onClick={() => setOpen(false)} />}
      <div className="main">
        <div className="topbar">
          <button className="icon-btn menu-btn" aria-label={open ? 'Fechar menu' : 'Abrir menu'} onClick={() => setOpen(!open)}>
            {open ? <X size={20} /> : <Menu size={20} />}
          </button>
          <span className="topbar-title">{current?.label}</span>
        </div>
        <main className="content">{children}</main>
      </div>
    </div>
  );
}
