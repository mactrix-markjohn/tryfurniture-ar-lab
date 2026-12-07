import { firestore, projectId } from '../../../lib/firebase-admin.mjs';
import { sameOrigin, sessionUser } from '../../../lib/session.mjs';
import { getListing } from '../../../lib/store.mjs';
import { shareId, sharedRooms } from '../../../lib/shared-room.mjs';

export const runtime = 'nodejs';
const orders = () => firestore().collection('orderRequests');
const error = (message, status) => Response.json({ error: message }, { status });

export async function GET(request) {
  if (!projectId) return error('Order requests are unavailable.', 503);
  const uid = await sessionUser(request);
  if (!uid) return error('Sign in to see order requests.', 401);
  const result = await orders().where('vendors', 'array-contains', uid).limit(100).get();
  return Response.json({ orders: result.docs.map(doc => {
    const { name, email, delivery, lines, created } = doc.data();
    return { id: doc.id, name, email, delivery, created, lines: lines.filter(line => line.vendor === uid)
      .map(({ vendor, ...line }) => line) };
  }).sort((a, b) => b.created - a.created) });
}

export async function POST(request) {
  if (!projectId) return error('Order requests are unavailable.', 503);
  if (!sameOrigin(request)) return error('Open the room to request an order.', 403);
  const { room, name, email, delivery, requestId } = await request.json().catch(() => ({})) || {};
  const clean = value => typeof value === 'string' ? value.trim() : '';
  if (typeof room !== 'string' || !shareId.test(room) || typeof requestId !== 'string' || !shareId.test(requestId)
    || !clean(name) || clean(name).length > 100 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(clean(email))
    || clean(email).length > 254 || !clean(delivery) || clean(delivery).length > 300) {
    return error('Enter your name, email, and delivery area.', 400);
  }
  const snapshot = (await sharedRooms().doc(room).get()).data();
  if (!snapshot) return error('This room is unavailable.', 404);
  const quantities = new Map();
  for (const item of snapshot.items) quantities.set(item.listingId, (quantities.get(item.listingId) || 0) + 1);
  const rows = await Promise.all([...quantities.keys()].map(getListing));
  if (rows.some(row => row?.status !== 'published' || !row.owner)) return error('A listing is no longer available.', 409);
  const lines = rows.map(row => ({ listingId: row.id, name: row.name, vendor: row.owner,
    quantity: quantities.get(row.id), priceKobo: snapshot.products.find(item => item.id === row.id).priceKobo }));
  const reference = orders().doc(requestId);
  const created = await firestore().runTransaction(async transaction => {
    const existing = (await transaction.get(reference)).data();
    if (existing) return existing.room === room;
    transaction.create(reference, { room, name: clean(name), email: clean(email), delivery: clean(delivery),
      lines, vendors: [...new Set(lines.map(line => line.vendor))], created: Date.now() });
    return true;
  });
  return created ? Response.json({ ok: true }) : error('Refresh the room and try again.', 409);
}
