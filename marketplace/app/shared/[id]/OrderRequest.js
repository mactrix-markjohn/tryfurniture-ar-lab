'use client';
import { useRef, useState } from 'react';

export default function OrderRequest({ room }) {
  const requestId = useRef(null);
  const [status, setStatus] = useState('');
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);
  async function submit(event) {
    event.preventDefault();
    requestId.current ||= Array.from(crypto.getRandomValues(new Uint8Array(16)), byte => byte.toString(16).padStart(2, '0')).join('');
    const details = Object.fromEntries(new FormData(event.currentTarget));
    setBusy(true);
    setStatus('');
    try {
      const response = await fetch('/api/orders', { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ ...details, room, requestId: requestId.current }) });
      const result = await response.json();
      if (!response.ok) throw new Error(result.error);
      setSent(true);
    } catch (error) { setStatus(error.message); }
    finally { setBusy(false); }
  }
  if (sent) return <p role="status">Order request sent. The sellers can contact you to confirm availability and delivery.</p>;
  return <form onSubmit={submit}>
    <label>Name<input name="name" autoComplete="name" maxLength={100} required /></label>
    <label>Email<input type="email" name="email" autoComplete="email" maxLength={254} required /></label>
    <label>Delivery area<input name="delivery" placeholder="Neighbourhood and city" maxLength={300} required /></label>
    {status && <p role="alert">{status}</p>}
    <button disabled={busy}>{busy ? 'Sending…' : 'Request these pieces'}</button>
  </form>;
}
