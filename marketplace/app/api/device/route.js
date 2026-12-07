import { randomInt, randomUUID } from 'node:crypto';
import { firestore, projectId } from '../../../lib/firebase-admin.mjs';
import { deviceSessions, pairingId, pairings, tokenHash, validToken } from '../../../lib/device.mjs';
import { sameOrigin, sessionUser } from '../../../lib/session.mjs';

export const runtime = 'nodejs';
const error = (message, status) => Response.json({ error: message }, { status });

export async function GET(request) {
  if (!projectId) return error('Account storage is unavailable.', 503);
  const id = request.nextUrl.searchParams.get('id');
  if (!pairingId.test(id || '')) return error('Invalid connection link.', 400);
  const pairing = (await pairings().doc(id).get()).data();
  if (!(pairing?.expires > Date.now())) return error('This connection link has expired.', 410);
  return Response.json({ code: pairing.code, connected: Boolean(pairing.uid) });
}

export async function POST(request) {
  if (!projectId) return error('Account storage is unavailable.', 503);
  if (!sameOrigin(request)) return error('Open TryFurniture to connect.', 403);
  const { action, id, token } = await request.json().catch(() => ({})) || {};
  if (action === 'start' && validToken(token)) {
    const id = randomUUID().replaceAll('-', '');
    const code = String(randomInt(100000, 1000000));
    await pairings().doc(id).create({ code, hash: tokenHash(token), expires: Date.now() + 600000 });
    return Response.json({ id, code });
  }
  if (action === 'disconnect' && validToken(token)) {
    await deviceSessions().doc(tokenHash(token)).delete();
    return Response.json({ ok: true });
  }
  if (!pairingId.test(typeof id === 'string' ? id : '')) return error('Invalid connection link.', 400);
  const reference = pairings().doc(id);
  if (action === 'approve') {
    if (request.headers.has('authorization')) return error('Connect through your web account.', 403);
    const uid = await sessionUser(request);
    if (!uid) return error('Sign in on the web first.', 401);
    const approved = await firestore().runTransaction(async transaction => {
      const pairing = (await transaction.get(reference)).data();
      if (!(pairing?.expires > Date.now()) || (pairing.uid && pairing.uid !== uid)) return false;
      if (!pairing.uid) {
        transaction.update(reference, { uid });
        transaction.set(deviceSessions().doc(pairing.hash), { uid, expires: Date.now() + 8 * 60 * 60000 });
      }
      return true;
    });
    return approved ? Response.json({ connected: true }) : error('Open a new connection link from the app.', 409);
  }
  if (action === 'poll' && validToken(token)) {
    const pairing = (await reference.get()).data();
    if (!(pairing?.expires > Date.now()) || pairing.hash !== tokenHash(token)) return error('The connection has expired.', 410);
    return Response.json({ connected: Boolean(pairing.uid) });
  }
  return error('Unknown connection request.', 400);
}
