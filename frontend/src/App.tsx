import { BrowserRouter, Route, Routes, Link } from 'react-router-dom';
import { Layout } from './components/Layout';
import { ToastProvider } from './components/Toast';
import { EmptyState } from './components/ui';
import Dashboard from './pages/Dashboard';
import Supermarkets from './pages/Supermarkets';
import Products from './pages/Products';
import Prices from './pages/Prices';
import ShoppingLists from './pages/ShoppingLists';
import Compare from './pages/Compare';

export default function App() {
  return (
    <BrowserRouter>
      <ToastProvider>
        <Layout>
          <Routes>
            <Route path="/" element={<Dashboard />} />
            <Route path="/supermercados" element={<Supermarkets />} />
            <Route path="/produtos" element={<Products />} />
            <Route path="/precos" element={<Prices />} />
            <Route path="/listas" element={<ShoppingLists />} />
            <Route path="/comparador" element={<Compare />} />
            <Route path="*" element={<EmptyState title="Página não encontrada" action={<Link to="/" className="btn btn-primary">Voltar ao início</Link>} />} />
          </Routes>
        </Layout>
      </ToastProvider>
    </BrowserRouter>
  );
}
