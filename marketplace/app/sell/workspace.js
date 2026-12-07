'use client';

import { useState } from 'react';
import { price } from '../../lib/catalogue.mjs';

export const pending = ['queued', 'uploading', 'submitting', 'processing'];
export const captions = {
  queued: 'Queued for generation',
  uploading: 'Uploading product photos',
  submitting: 'Submitting to Tripo',
  processing: 'Generating your 3D model',
  review: 'Ready for your review',
  failed: 'Generation stopped',
  published: 'Listing is live',
};

const stateGroup = item => {
  if (item.status === 'failed' || item.error) return 'attention';
  return pending.includes(item.status) ? 'processing' : item.status;
};

const statuses = {
  all: 'All',
  processing: 'In progress',
  review: 'Ready for review',
  published: 'Live',
  attention: 'Needs attention',
};

const nav = { overview: 'Overview', listings: 'Listings', requests: 'Requests' };

export function SellerNavigation({ section, onChange, busy }) {
  return <nav className="seller-nav" aria-label="Seller navigation">
    {Object.entries(nav).map(([id, label]) => <button key={id} type="button"
      aria-current={section === id ? 'page' : undefined} onClick={() => onChange(id)} disabled={busy}>{label}</button>)}
  </nav>;
}

export function SellerOverview({ listings, requests, loading, onChange, onOpen }) {
  const review = listings.filter(item => ['review', 'attention'].includes(stateGroup(item)));
  const published = listings.filter(item => item.status === 'published').length;
  return <>
    <div className="seller-stat-grid">
      {[
        ['Live listings', published, 'listings'],
        ['Needs attention', review.length, 'listings'],
        ['Quote requests', requests.length, 'requests'],
      ].map(([label, count, section]) => <button type="button" className="store-panel seller-stat" key={label}
        onClick={() => onChange(section)}>
        <span>{label}</span><strong>{loading ? '…' : count}</strong>
      </button>)}
    </div>
    <div className="seller-overview-grid">
      <section className="store-panel">
        <h2>Needs attention</h2>
        {loading ? <p role="status">Loading listings…</p> :
          review.length ? <ul className="seller-overview-list">{review.slice(0, 4).map(item => <li key={item.id}>
            <strong>{item.name}</strong><span>{captions[item.status]}</span>
            <button type="button" className="secondary" onClick={() => onOpen(item)}>Open listing</button>
          </li>)}</ul> : <p>Listings that need review or follow-up will appear here.</p>}
      </section>
      <section className="store-panel">
        <h2>Recent requests</h2>
        {loading ? <p role="status">Loading requests…</p> : requests.length ? <>
          <ul className="seller-overview-list">{requests.slice(0, 3).map(request =>
            <li key={request.id}><strong>{request.name}</strong><span>{request.delivery}</span></li>)}</ul>
          <button type="button" className="secondary" onClick={() => onChange('requests')}>View requests</button>
        </> : <p>Buyer requests from shared rooms will appear here.</p>}
      </section>
    </div>
  </>;
}

export function SellerListings({ listings, loading, onOpen }) {
  const [filter, setFilter] = useState('all');
  const [search, setSearch] = useState('');
  const query = search.trim().toLocaleLowerCase();
  const visible = listings.filter(item =>
    (filter === 'all' || filter === stateGroup(item)) &&
    (!query || [item.name, item.seller].some(value => value?.toLocaleLowerCase().includes(query)))
  );

  if (loading) return <p className="store-notice" role="status">Loading your listings…</p>;
  if (!listings.length) return <p className="store-notice">Create your first listing to add furniture to the marketplace.</p>;

  return <>
    <div className="store-panel seller-list-controls">
      <label>Search listings<input type="search" value={search} onChange={event => setSearch(event.target.value)} placeholder="Product or shop name" /></label>
      <div className="seller-filters" role="group" aria-label="Listing status">
        {Object.entries(statuses).map(([id, label]) => <button key={id} type="button"
          aria-pressed={filter === id} onClick={() => setFilter(id)}>{label}</button>)}
      </div>
    </div>
    {visible.length ? <ul className="seller-list">
      {visible.map(item => <li key={item.id}>
        <span className="seller-list-thumb" aria-hidden="true">
          {item.posterUrl && <img src={item.posterUrl} alt="" width="52" height="40" />}
        </span>
        <div className="seller-list-name"><strong>{item.name}</strong><span>{item.seller}</span></div>
        <span className={`seller-badge seller-badge-${stateGroup(item)}`}>{item.error ? 'Needs attention' : captions[item.status]}</span>
        <strong className="seller-list-price">{price(item.priceKobo)}</strong>
        <button type="button" className="secondary" onClick={() => onOpen(item)} aria-label={`Open ${item.name}`}>Open</button>
      </li>)}
    </ul> : <p className="store-notice" role="status">No listings match your search.</p>}
  </>;
}

const date = new Intl.DateTimeFormat('en-NG', { dateStyle: 'medium', timeZone: 'Africa/Lagos' });

export function SellerRequests({ requests, loading }) {
  const [selectedId, setSelectedId] = useState(null);
  const selected = requests.find(item => item.id === selectedId) || requests[0];
  if (loading) return <p className="store-notice" role="status">Loading your requests…</p>;
  if (!selected) return <p className="store-notice">Buyer requests from shared rooms will appear here.</p>;
  return <div className="seller-overview-grid">
    <section className="store-panel seller-request-list" aria-label="Buyer requests">
      {requests.map(request => <button type="button" key={request.id} aria-pressed={request.id === selected.id}
        onClick={() => setSelectedId(request.id)}>
        <strong>{request.name}</strong><span>{request.delivery}</span>
        {request.created && <small>{date.format(request.created)}</small>}
      </button>)}
    </section>
    <section className="store-panel">
      <h2>{selected.name}</h2>
      <p>Delivery area · {selected.delivery}</p>
      <ul className="workspace-list">
        {selected.lines.map(line => <li key={line.listingId}>
          <span>{line.quantity} × {line.name}</span><strong>{price(line.priceKobo * line.quantity)}</strong>
        </li>)}
      </ul>
      <a className="button" href={`mailto:${encodeURIComponent(selected.email)}`}>Reply by email</a>
    </section>
  </div>;
}
