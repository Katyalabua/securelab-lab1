const CSRF_HEADER = 'X-CSRF-TOKEN';
let csrfToken = null;
async function csrfFetch(url, options = {}) {
  if (!csrfToken) {
    const r = await fetch('/api/auth/csrf-token', { credentials: 'same-origin' });
    if (r.ok) csrfToken = (await r.json()).token;
  }
  const headers = { ...options.headers, ...(csrfToken ? { [CSRF_HEADER]: csrfToken } : {}) };
  const response = await fetch(url, { ...options, headers, credentials: 'same-origin' });
  if (response.status === 400 || response.status === 401) csrfToken = null;
  return response;
}
function resetCsrf() { csrfToken = null; }