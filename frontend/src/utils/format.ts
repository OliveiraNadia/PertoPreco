const brl = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const dateTime = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' });
const date = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short' });

export const money = (v: number | null | undefined) => (v === null || v === undefined ? '—' : brl.format(v));
export const fmtDateTime = (iso: string | null | undefined) => (iso ? dateTime.format(new Date(iso)) : '—');
export const fmtDate = (iso: string | null | undefined) => (iso ? date.format(new Date(iso)) : '—');
export const km = (v: number | null | undefined) => (v === null || v === undefined ? '—' : `${v.toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 })} km`);
export const pct = (v: number | null | undefined) => (v === null || v === undefined ? '—' : `${v.toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`);

/** Converts an ISO date to the value of an <input type="datetime-local">. */
export const toLocalInput = (iso: string | null | undefined) => {
  if (!iso) return '';
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
};
export const fromLocalInput = (v: string) => (v ? new Date(v).toISOString() : null);

/** Client-side mirrors of the server validations (the server remains the source of truth). */
export const validators = {
  cnpj(value: string): boolean {
    const d = value.replace(/\D/g, '');
    if (d.length !== 14 || /^(\d)\1+$/.test(d)) return false;
    const calc = (len: number) => {
      const w = len === 12 ? [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
      const s = w.reduce((acc, wi, i) => acc + Number(d[i]) * wi, 0) % 11;
      return s < 2 ? 0 : 11 - s;
    };
    return calc(12) === Number(d[12]) && calc(13) === Number(d[13]);
  },
  gtin(value: string): boolean {
    if (!/^\d{8}$|^\d{12,14}$/.test(value)) return false;
    let sum = 0;
    let weight = 3;
    for (let i = value.length - 2; i >= 0; i--) { sum += Number(value[i]) * weight; weight = weight === 3 ? 1 : 3; }
    return (10 - (sum % 10)) % 10 === Number(value[value.length - 1]);
  },
};
