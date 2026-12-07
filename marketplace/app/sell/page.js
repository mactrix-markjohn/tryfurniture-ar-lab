'use client';

import { useCallback, useEffect, useRef, useState } from 'react';
import { createUserWithEmailAndPassword, GoogleAuthProvider, signInWithEmailAndPassword, signInWithPopup } from 'firebase/auth';
import { sampleFurniture } from '../../lib/samples.mjs';
import { firebaseClient } from '../../lib/firebase-client';
import { categories, price } from '../../lib/catalogue.mjs';
import { StorefrontFooter, StorefrontHeader } from '../components/storefront';
import { captions, pending, SellerListings, SellerNavigation, SellerOverview, SellerRequests } from './workspace';

const views = ['front', 'left', 'back', 'right'];
async function api(path, options) {
  const response = await fetch(`/api/${path}`, { cache: 'no-store', ...options });
  const data = await response.json();
  if (!response.ok) throw new Error(data.error || 'The request failed.');
  return data;
}

function Preview({ listing }) {
  return <model-viewer
    src={listing.modelUrl} alt={`3D model of ${listing.name}`} camera-controls
    touch-action="pan-y" shadow-intensity="0.85"
    ar={listing.arReady ? '' : undefined} ar-modes="webxr scene-viewer quick-look" ar-scale="fixed"
  />;
}

export default function SellerWorkspace() {
  const [mode, setMode] = useState('demo');
  const [tripo, setTripo] = useState(null);
  const [listing, setListing] = useState(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState('');
  const [approved, setApproved] = useState(false);
  const [account, setAccount] = useState(null);
  const [authBusy, setAuthBusy] = useState(false);
  const [mine, setMine] = useState([]);
  const [section, setSection] = useState('overview');
  const [loadingWorkspace, setLoadingWorkspace] = useState(true);
  const [draftSummary, setDraftSummary] = useState(null);
  const workflowTitle = useRef(null);
  const [orders, setOrders] = useState([]);
  const [step, setStep] = useState(0);
  const [sample, setSample] = useState('armchair');
  const [creating, setCreating] = useState(false);
  const [wizardKey, setWizardKey] = useState(0);
  const [pairing, setPairing] = useState(null);
  const [connected, setConnected] = useState(false);
  const photoUrls = useRef(new Map());
  const workspaceRequest = useRef(0);
  const [photos, setPhotos] = useState({});
  const live = mode === 'live';
  useEffect(() => {
    const urls = photoUrls.current;
    return () => { for (const url of urls.values()) URL.revokeObjectURL(url); };
  }, []);

  function previewPhoto(event, angle) {
    if (photoUrls.current.has(angle)) URL.revokeObjectURL(photoUrls.current.get(angle));
    const file = event.target.files[0];
    const url = file ? URL.createObjectURL(file) : '';
    photoUrls.current.set(angle, url);
    setPhotos(previous => ({ ...previous, [angle]: url }));
  }

  function newListing() {
    for (const url of photoUrls.current.values()) URL.revokeObjectURL(url);
    photoUrls.current.clear();
    setPhotos({});
    setWizardKey(value => value + 1);
    setMode(tripo?.tripoConnected ? 'live' : 'demo');
    setSample('armchair');
    setListing(null);
    setApproved(false);
    setStep(0);
    setCreating(true);
    setSection('listings');
    setDraftSummary(null);
    setNotice('');
    history.replaceState(null, '', '/sell');
  }

  function selectSection(next) {
    setSection(next);
    if (next !== 'listings') history.replaceState(null, '', '/sell');
    if (next === 'listings' && listing) history.replaceState(null, '', `/sell?listing=${listing.id}`);
  }

  function openListing(item) {
    setSection('listings');
    setCreating(false);
    setApproved(false);
    setListing(item);
    setNotice('');
    history.replaceState(null, '', `/sell?listing=${item.id}`);
  }

  const refreshWorkspace = useCallback(async (signedIn) => {
    const version = ++workspaceRequest.current;
    try {
      const [result, inbox] = await Promise.all([api('listings/mine'), signedIn ? api('orders') : null]);
      if (workspaceRequest.current !== version) return;
      setMine(result.listings);
      setOrders(inbox?.orders || []);
    } finally {
      if (workspaceRequest.current === version) setLoadingWorkspace(false);
    }
  }, []);

  const pairingId = pairing?.id;
  async function approveDevice() {
    setAuthBusy(true);
    setNotice('');
    try {
      await api('device', { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ action: 'approve', id: pairingId }) });
      setConnected(true);
    } catch (error) { setNotice(error.message); }
    finally { setAuthBusy(false); }
  }

  useEffect(() => {
    api('mode').then(setTripo).catch(error => setNotice(error.message));
    api('auth/config').then(setAccount).catch(error => setNotice(error.message));
    const id = new URLSearchParams(location.search).get('connect');
    if (id) {
      setPairing({ id });
      api(`device?id=${encodeURIComponent(id)}`)
        .then(result => { setPairing({ id, ...result }); setConnected(result.connected); })
        .catch(error => { setPairing({ id, error: error.message }); });
    }
  }, []);

  const canSell = account && (!account.required || account.signedIn);
  const signedIn = account?.signedIn;
  useEffect(() => {
    if (canSell && !pairingId) refreshWorkspace(signedIn).catch(error => setNotice(error.message));
  }, [canSell, signedIn, pairingId, refreshWorkspace]);
  useEffect(() => {
    if (!canSell) return;
    const saved = new URLSearchParams(location.search).get('listing');
    if (!saved) return;
    let active = true;
    setSection('listings');
    api(`listings/${encodeURIComponent(saved)}`)
      .then(result => { if (active && result.status) setListing(result); })
      .catch(error => { if (active) setNotice(error.message); });
    return () => { active = false; };
  }, [canSell]);

  const listingId = listing?.id;
  useEffect(() => {
    if (section === 'listings' && (creating || listingId)) workflowTitle.current?.focus();
  }, [section, creating, listingId, step]);

  const needsCredits = mode === 'live' && tripo?.estimatedCredits != null && tripo.credits < tripo.estimatedCredits;
  const polling = pending.includes(listing?.status) && !(listing?.status === 'submitting' && listing?.error);
  useEffect(() => {
    if (!listingId || !polling) return;
    let canceled = false;
    let timer;
    async function poll() {
      try {
        const result = await api(`listings/${listingId}`);
        if (!canceled) {
          setListing(result);
          setMine(items => items.map(item => item.id === result.id ? result : item));
        }
      } catch (error) {
        if (!canceled) setNotice(error.message);
      }
      if (!canceled) timer = setTimeout(poll, 1800);
    }
    timer = setTimeout(poll, 1800);
    return () => { canceled = true; clearTimeout(timer); };
  }, [listingId, polling]);

  async function generate(event) {
    event.preventDefault();
    const body = new FormData(event.currentTarget);
    if (!live) {
      body.set('sample', sample);
      for (const dimension of ['width', 'depth', 'height']) body.set(dimension, sampleFurniture[sample][dimension]);
    }
    if (step === 0) { setStep(1); return; }
    if (step === 1) {
      setDraftSummary({
        name: body.get('name'),
        seller: body.get('seller'),
        cost: Number(body.get('price')) * 100,
        dimensions: ['width', 'depth', 'height'].map(field => body.get(field)),
      });
      setStep(2);
      return;
    }
    setNotice('');
    setApproved(false);
    setBusy(true);
    try {
      const saved = await api('listings', { method: 'POST', body });
      setListing(saved);
      setCreating(false);
      setMine(items => [saved, ...items]);
      history.replaceState(null, '', `/sell?listing=${saved.id}`);
    } catch (error) {
      setNotice(error.message);
    } finally {
      setBusy(false);
    }
  }

  async function publish() {
    setBusy(true);
    setNotice('');
    try {
      setListing(await api(`listings/${listingId}/publish`, { method: 'POST' }));
      await refreshWorkspace(signedIn);
    } catch (error) {
      setNotice(error.message);
    } finally {
      setBusy(false);
    }
  }

  async function authenticate(event) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const registering = event.nativeEvent.submitter?.value === 'register';
    setAuthBusy(true);
    setNotice('');
    try {
      const client = firebaseClient(account.config);
      const authenticateUser = registering ? createUserWithEmailAndPassword : signInWithEmailAndPassword;
      const result = await authenticateUser(client, form.get('email'), form.get('password'));
      await completeSignIn(result.user);
    } catch (error) {
      const message = error.code === 'auth/email-already-in-use' ? 'This email already has an account. Sign in instead.'
        : 'Sign-in could not be completed. Check your email and password and try again.';
      setNotice(message);
    } finally {
      setAuthBusy(false);
    }
  }

  async function completeSignIn(user) {
    await api('auth/session', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ idToken: await user.getIdToken() }),
    });
    setLoadingWorkspace(true);
    setAccount({ ...account, signedIn: true });
  }

  async function authenticateGoogle() {
    setAuthBusy(true);
    setNotice('');
    try {
      const provider = new GoogleAuthProvider();
      provider.setCustomParameters({ prompt: 'select_account' });
      const result = await signInWithPopup(firebaseClient(account.config), provider);
      await completeSignIn(result.user);
    } catch (error) {
      const messages = {
        'auth/popup-blocked': 'Allow pop-ups for this site, then try Google sign-in again.',
        'auth/account-exists-with-different-credential': 'An account already uses this email. Sign in with its existing method.',
        'auth/network-request-failed': 'Check your connection and try Google sign-in again.',
      };
      if (!['auth/popup-closed-by-user', 'auth/cancelled-popup-request'].includes(error.code)) {
        setNotice(messages[error.code] || 'Google sign-in could not be completed. Please try again.');
      }
    } finally {
      setAuthBusy(false);
    }
  }

  async function endSession() {
    setNotice('');
    try {
      await api('auth/session', {
        method: 'POST', headers: { 'Content-Type': 'application/json' }, body: '{"idToken":null}',
      });
      workspaceRequest.current++;
      setAccount({ ...account, signedIn: false });
      setMine([]);
      setSection('overview');
      setOrders([]);
      setCreating(false);
      setListing(null);
      setApproved(false);
      history.replaceState(null, '', '/sell');
    } catch (error) {
      setNotice(error.message);
    }
  }

  const authPanel = account?.required && !account.signedIn && account.config && <form onSubmit={authenticate} className="review">
    <h2>Sign in to TryFurniture</h2>
    <button type="button" onClick={authenticateGoogle} disabled={authBusy}>Continue with Google</button>
    <label>Email <input name="email" type="email" autoComplete="email" required /></label>
    <label>Password <input name="password" type="password" autoComplete="current-password" minLength={6} required /></label>
    <div className="actions"><button type="submit" value="login" disabled={authBusy}>Sign in</button>
      <button type="submit" value="register" className="secondary" disabled={authBusy}>Create account</button></div>
  </form>;

  if (pairing) return <main className="shell connect">
    <header className="nav"><a href="/"><strong>TryFurniture</strong></a></header>
    <section className="section">
      <h2>Connect the room designer</h2>
      {pairing.error ? <p role="alert">{pairing.error}</p> : connected ? <p role="status">Connected. Return to the TryFurniture app.</p> : <>
        {pairing.code && <p>Confirm this code matches the one in the app. <strong className="pairing-code">{pairing.code}</strong></p>}
        {authPanel}
        {signedIn && pairing.code && <button onClick={approveDevice} disabled={authBusy}>Connect this device</button>}
      </>}
      {notice && <p role="alert">{notice}</p>}
    </section>
  </main>;

  return <>
    <StorefrontHeader />
    <main className="store-container store-page">
      {!canSell ? <>
        <div className="seller-auth">
          <img src="/storefront/room-wide.webp" alt="A living room furnished with a sofa, table and armchair" />
          <section className="seller-auth-content">
            <p className="store-label">For furniture sellers</p>
            <h1>Seller workspace</h1>
            <p>Create furniture listings and respond to buyers.</p>
            {authPanel}
            {!account && !notice && <p role="status">Loading sign-in…</p>}
            {account?.required && !account.config && <p role="status">Seller sign-in is temporarily unavailable.</p>}
            {notice && <p className="seller-alert" role="alert">{notice}</p>}
          </section>
        </div>
      </> : <div className="seller-layout">
        <SellerNavigation section={section} onChange={selectSection} busy={busy} />
        <section className="seller-workspace">
          <header className="section-heading">
            <div>
              <p className="store-label">Seller workspace</p>
              <h1>{{ overview: 'Seller overview', listings: 'Listings', requests: 'Quote requests' }[section]}</h1>
            </div>
            <div className="actions">
              {section !== 'requests' && <button type="button" onClick={creating ? () => selectSection('listings') : newListing} disabled={busy}>
                {creating ? 'Continue listing' : 'New listing'}
              </button>}
              {signedIn && <button type="button" className="secondary" onClick={endSession} disabled={busy}>Sign out</button>}
            </div>
          </header>
          {tripo?.sampleOnly && <p className="seller-preview-note">Preview workspace · Use a sample model to test publishing.</p>}
          {notice && <p className="seller-alert" role="alert">{notice}</p>}
          {section === 'overview' && <SellerOverview listings={mine} requests={orders} loading={loadingWorkspace}
            onChange={selectSection} onOpen={openListing} />}
          {section === 'requests' && <SellerRequests requests={orders} loading={loadingWorkspace} />}
          {section === 'listings' && !listing && !creating && <SellerListings listings={mine} loading={loadingWorkspace} onOpen={openListing} />}
          {section === 'listings' && listing && <button type="button" className="secondary" disabled={busy}
            onClick={() => { setListing(null); history.replaceState(null, '', '/sell'); }}>Back to listings</button>}
        {creating && <form onSubmit={generate} key={wizardKey} className="wizard seller-wizard" hidden={section !== 'listings'}>
          <h2 tabIndex={-1} ref={workflowTitle}>{['Add product details', 'Add product photos', 'Review your listing'][step]}</h2>
          <ol className="steps">{['Details', 'Photos', 'Review'].map((name, index) =>
            <li key={name} aria-current={step === index ? 'step' : undefined}>{name}</li>)}</ol>
          <div hidden={step !== 0} className="step-fields">
            <label><span id="seller-model-source">Model source</span>
              <select aria-labelledby="seller-model-source" name="generation" value={mode} onChange={event => setMode(event.target.value)}>
                <option value="live" disabled={!tripo?.tripoConnected}>Generate from product photos</option>
                <option value="demo">Use a sample model</option>
              </select>
            </label>
            <div className="fields">
              <label>Product name <input name="name" maxLength={100} required placeholder="Modern armchair" /></label>
              <label>Shop name <input name="seller" maxLength={100} required placeholder="Your shop name" /></label>
            </div>
            <label>Price in naira <input name="price" inputMode="decimal" type="number" min="0.01" max="100000000" step="0.01" required /></label>
            {!live && <label><span id="seller-sample-model">Sample model</span>
              <select aria-labelledby="seller-sample-model" value={sample} onChange={event => setSample(event.target.value)}>
                {Object.entries(sampleFurniture).map(([id, item]) => <option key={id} value={id}>{item.name}</option>)}
              </select>
            </label>}
            <div className="fields dimensions" hidden={!live}>
              {['width', 'depth', 'height'].map(field => <label key={field} className="capitalized">{field} (cm)
                <input name={field} type="number" min="1" max="2000" step="0.1" required={live} />
              </label>)}
            </div>
            {live && <label><span id="seller-category">Category</span>
              <select aria-labelledby="seller-category" name="category" defaultValue="" required={live}>
                <option value="" disabled>Choose a category</option>
                {Object.entries(categories).map(([key, label]) => <option key={key} value={key}>{label}</option>)}
              </select>
            </label>}
            <label>Description <textarea name="description" maxLength={1200} rows={3} /></label>
          </div>
          <div hidden={step !== 1} className="step-fields">
            {live ? <p className="muted">Use four separate photos of the same piece. Keep the whole piece in frame and use even lighting. JPEG or PNG, up to 8 MB per photo.</p>
              : <p className="muted">Photos are optional when using the sample {sampleFurniture[sample].name.toLowerCase()}.</p>}
            <div className="photo-grid">{views.map(view => <label className="photo-slot" key={view}>
              <span className="capitalized">{view} view</span>
              {photos[view] ? <img src={photos[view]} alt={`${view} upload`} /> :
                <span className="seller-photo-placeholder" aria-hidden="true">
                  <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.5">
                    <path d="M3 7h4l2-3h6l2 3h4v12H3ZM15 13a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z" />
                  </svg>
                </span>}
              <input name={view} type="file" accept="image/jpeg,image/png" onChange={event => previewPhoto(event, view)}
                required={live && step > 0} />
            </label>)}</div>
          </div>
          {step === 2 && draftSummary && <div className="store-panel seller-draft-summary">
            <h3>{draftSummary.name}</h3>
            <p>{draftSummary.seller} · {price(draftSummary.cost)}</p>
            <p>{draftSummary.dimensions[0]} W × {draftSummary.dimensions[1]} D × {draftSummary.dimensions[2]} H cm</p>
            <p>{live ? `${Object.values(photos).filter(Boolean).length} photos selected` : `Sample model · ${sampleFurniture[sample].name}`}</p>
            <p>{live ? 'You can check the model before publishing the listing.' : 'Use the sample model to test publishing and AR placement.'}</p>
            {live && tripo?.estimatedCredits != null && <p>{tripo.estimatedCredits} Tripo credits for this generation.</p>}
            {needsCredits && <p role="alert">The connected account has {tripo.credits} credits.</p>}
          </div>}
          <div className="actions">
            {step > 0 && <button type="button" className="secondary" onClick={() => setStep(step - 1)}>Back</button>}
            <button type="submit" disabled={busy || (step === 2 && needsCredits)}>
              {busy ? 'Submitting…' : ['Continue to photos', 'Review submission', 'Generate preview'][step]}
            </button>
          </div>
        </form>}
        {section === 'listings' && listing && <section className="review seller-listing-detail">
          <p className="seller">{listing.name}{listing.demo && ' · Demo asset'}</p>
          <h2 tabIndex={-1} ref={workflowTitle} aria-live="polite">{captions[listing.status]}</h2>
          {listing.error && <p>{listing.error}</p>}
          {polling && <progress max="100" value={listing.progress} aria-label="Model generation progress" />}
          {listing.modelUrl && <Preview listing={listing} />}
          {listing.modelDimensionsCm && <p className="muted">
            Model measures {listing.modelDimensionsCm[0]} W × {listing.modelDimensionsCm[2]} D × {listing.modelDimensionsCm[1]} H cm.
          </p>}
          {listing.photos.length > 0 && <ul className="photos" aria-label="Uploaded product photos">
            {listing.photos.map(photo => <li key={photo.view}><img src={photo.url} alt={`${photo.view} photo of ${listing.name}`} /><span>{photo.view}</span></li>)}
          </ul>}
          {listing.status === 'review' && <>
            <p>{listing.scaleChecked
              ? 'Check the model orientation, finish, and shape before publishing.'
              : 'The model proportions differ from the seller measurements. It will publish as a 3D preview only.'}</p>
            <label className="approval"><input type="checkbox" checked={approved} onChange={e => setApproved(e.target.checked)} /> I reviewed the preview.</label>
            <button onClick={publish} disabled={!approved || busy}>Publish listing</button>
          </>}
          {listing.status === 'published' && <a href={`/products/${listing.id}`}>See the marketplace listing</a>}
        </section>}
        </section>
      </div>}
    </main>
    <StorefrontFooter />
  </>;
}
