export interface LocationPreset { id: string; label: string; latitude: number; longitude: number }

/** Reference points of the pilot region (São Paulo). Coordinates are public landmarks. */
export const locationPresets: LocationPreset[] = [
  { id: 'paulista', label: 'Av. Paulista (MASP)', latitude: -23.5614, longitude: -46.6559 },
  { id: 'liberdade', label: 'Liberdade', latitude: -23.5587, longitude: -46.6350 },
  { id: 'pinheiros', label: 'Pinheiros', latitude: -23.5670, longitude: -46.6930 },
  { id: 'santana', label: 'Santana', latitude: -23.5010, longitude: -46.6250 },
];
