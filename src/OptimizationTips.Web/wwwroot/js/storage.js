// Tiny localStorage wrapper for the progress service. Private browsing or a full quota
// must never break the page, so every call swallows storage errors.
export function load(key) {
  try { return localStorage.getItem(key); } catch { return null; }
}

export function save(key, value) {
  try { localStorage.setItem(key, value); } catch { /* private mode or quota */ }
}

export function remove(key) {
  try { localStorage.removeItem(key); } catch { /* private mode */ }
}
