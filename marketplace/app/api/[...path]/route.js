import { isCategory } from '../../../lib/catalogue.mjs';
import { sampleFurniture } from '../../../lib/samples.mjs';
import { createHash, randomUUID } from 'node:crypto';
import { NextResponse } from 'next/server';
import { maxPhoto, views } from '../../../lib/config.mjs';
import { findListings, getListing, insertListing, ownerListings, product, review, updateListing } from '../../../lib/store.mjs';
import { auth, projectId } from '../../../lib/firebase-admin.mjs';
import { sameOrigin, sessionCookie, sessionUser } from '../../../lib/session.mjs';
import { tripoStatus } from '../../../lib/tripo.mjs';
import { readMedia, removeMedia, saveMedia } from '../../../lib/media.mjs';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

const error = (message, status = 400) => Response.json({ error: message }, { status });
const idPattern = /^[a-f0-9-]{36}$/i;
const sessionDuration = 5 * 24 * 60 * 60 * 1000;

export async function GET(request, context) {
  const [root, id, kind, view, extra] = (await context.params).path;
  if (root === 'mode' && !id) return Response.json(process.env.TRYFURNITURE_PREVIEW === '1'
    ? { tripoConnected: false, sampleOnly: true }
    : await tripoStatus());
  if (root === 'auth' && id === 'config' && !kind) {
    const emulator = Boolean(process.env.FIREBASE_AUTH_EMULATOR_HOST);
    const config = projectId && (emulator || process.env.FIREBASE_WEB_API_KEY) ? {
      projectId,
      authDomain: `${projectId}.firebaseapp.com`,
      apiKey: emulator ? 'demo-tryfurniture-key' : process.env.FIREBASE_WEB_API_KEY,
      ...(emulator ? { emulator: 'http://' + process.env.FIREBASE_AUTH_EMULATOR_HOST } : {}),
    } : null;
    return Response.json({ config, required: Boolean(projectId), signedIn: Boolean(projectId && await sessionUser(request)) });
  }
  if (root !== 'listings' || extra) return error('Not found.', 404);
  if (!id) {
    const products = await findListings('published');
    return Response.json({ products: products.map(product) });
  }
  if (id === 'mine' && !kind) {
    const owner = projectId ? await sessionUser(request) : null;
    if (projectId && !owner) return error('Sign in to see your listings.', 401);
    return Response.json({ listings: (await ownerListings(owner)).map(review) });
  }
  if (!idPattern.test(id)) return error('Listing not found.', 404);
  const row = await getListing(id);
  if (!row) return error('Listing not found.', 404);
  if (projectId && (row.status !== 'published' || kind !== 'model')) {
    const isOwner = row.owner && row.owner === await sessionUser(request);
    if (!isOwner && row.status === 'published' && !kind) return Response.json(product(row));
    if (!isOwner) return error('Listing not found.', 404);
  }
  if (!kind) return Response.json(review(row));
  let filename;
  let type;
  if (kind === 'model' && !view && row.model_dims) {
    filename = 'model.glb';
    type = 'model/gltf-binary';
  } else if (kind === 'photo' && views.includes(view)) {
    const photo = JSON.parse(row.photos)[view];
    ({ filename, type } = photo || {});
  }
  if (!filename) return error('File not found.', 404);
  try {
    const file = await readMedia(id, filename);
    return new Response(file, { headers: { 'Content-Type': type, 'X-Content-Type-Options': 'nosniff' } });
  } catch {
    return error('File unavailable.', 404);
  }
}

export async function POST(request, context) {
  const [root, id, action, extra] = (await context.params).path;
  if (!sameOrigin(request)) return error('Open the marketplace before submitting.', 403);
  if (root === 'auth' && id === 'session' && !action && projectId) {
    const { idToken } = await request.json().catch(() => ({})) || {};
    const result = NextResponse.json({ ok: true });
    const options = { httpOnly: true, sameSite: 'lax', secure: request.nextUrl.protocol === 'https:', path: '/' };
    if (idToken === null) {
      result.cookies.set(sessionCookie, '', { ...options, maxAge: 0 });
      return result;
    }
    if (typeof idToken !== 'string' || idToken.length > 8192) return error('Sign in to continue.', 401);
    try {
      const token = await auth().verifyIdToken(idToken);
      if (Date.now() / 1000 - token.auth_time > 300) return error('Sign in again to continue.', 401);
      const cookie = await auth().createSessionCookie(idToken, { expiresIn: sessionDuration });
      result.cookies.set(sessionCookie, cookie, { ...options, maxAge: sessionDuration / 1000 });
      return result;
    } catch {
      return error('Sign-in could not be verified.', 401);
    }
  }
  if (root !== 'listings' || extra) return error('Not found.', 404);
  const owner = projectId ? await sessionUser(request) : null;
  if (projectId && !owner) return error('Sign in to manage listings.', 401);
  if (id && action === 'publish') {
    if (!idPattern.test(id)) return error('Listing not found.', 404);
    const row = await getListing(id);
    if (!row || (projectId && row.owner !== owner)) return error('Listing not found.', 404);
    const updated = await updateListing(id, { status: 'published', updated: Date.now() }, { status: 'review', owner });
    if (!updated) return error('The model must be ready for review.', 409);
    return Response.json(review(await getListing(id)));
  }
  if (id || action) return error('Not found.', 404);
  if (Number(request.headers.get('content-length')) > 4 * maxPhoto + 128 * 1024) {
    return error('Use four photos under 8 MB each.', 413);
  }
  const form = await request.formData().catch(() => null);
  if (!form) return error('Upload the listing as form data.');
  const sample = form.get('sample');
  const source = form.get('generation');
  if (source === 'live' && process.env.TRYFURNITURE_PREVIEW === '1') {
    return error('Use a sample model in preview.', 403);
  }
  const mode = source === 'live' ? 'live' : Object.hasOwn(sampleFurniture, sample) ? `demo:${sample}` : 'demo';
  const name = String(form.get('name') || '').trim();
  const seller = String(form.get('seller') || '').trim();
  const description = String(form.get('description') || '').trim();
  const category = form.get('category') || null;
  if (category !== null && !isCategory(category)) return error('Choose a furniture category.');
  const price = Number(form.get('price'));
  const [width, height, depth] = ['width', 'height', 'depth'].map(key => Number(form.get(key)));
  if (!name || name.length > 100 || !seller || seller.length > 100 || description.length > 1200
    || !Number.isFinite(price) || price < 0.01 || price > 100000000
    || [width, height, depth].some(n => !Number.isFinite(n) || n < 1 || n > 2000)) {
    return error('Enter a product and seller name, a price, and valid dimensions in centimetres.');
  }

  const files = [];
  for (const view of views) {
    const file = form.get(view);
    if (!file?.size && mode !== 'live') continue;
    if (!(file instanceof File) || !file.size || file.size > maxPhoto) {
      return error(`Add a ${view} photo in JPEG or PNG format under 8 MB.`);
    }
    const bytes = Buffer.from(await file.arrayBuffer());
    const png = bytes.subarray(0, 8).equals(Buffer.from('89504e470d0a1a0a', 'hex'));
    const jpeg = bytes.subarray(0, 3).equals(Buffer.from('ffd8ff', 'hex'));
    if (!png && !jpeg) return error(`The ${view} photo must be JPEG or PNG.`);
    files.push({ view, bytes, filename: `${view}.${png ? 'png' : 'jpg'}`, type: png ? 'image/png' : 'image/jpeg' });
  }
  if (new Set(files.map(file => createHash('sha256').update(file.bytes).digest('hex'))).size < files.length) {
    return error('Each photo slot needs a different angle of the same piece.');
  }

  const listingId = randomUUID();
  const photos = Object.fromEntries(files.map(({ view, filename, type }) => [view, { filename, type }]));
  try {
    for (const { filename, bytes, type } of files) await saveMedia(listingId, filename, bytes, type);
    const now = Date.now();
    await insertListing({
      id: listingId, owner, name, seller, description, category, price_kobo: Math.round(price * 100),
      width_cm: width, height_cm: height, depth_cm: depth, mode, photos: JSON.stringify(photos),
      status: 'queued', created: now, updated: now, progress: 0, scale_ok: 0,
    });
  } catch (cause) {
    await removeMedia(listingId, files.map(file => file.filename)).catch(() => {});
    console.error('Could not save the listing:', cause.message);
    return error('Could not save the listing. Try again.', 500);
  }
  return Response.json(review(await getListing(listingId)), { status: 201 });
}
