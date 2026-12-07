import { firestore, projectId } from '../../../lib/firebase-admin.mjs';
import { captureMethods, validateShell } from '../../../lib/room-shell.mjs';
import { sameOrigin, sessionUser } from '../../../lib/session.mjs';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

// Saved room shells (the measured walls, floor and openings of a room).
const scans = uid => firestore().collection('designers').doc(uid).collection('scans');
const error = (message, status) => Response.json({ error: message }, { status });
const idPattern = /^[a-f0-9-]{36}$/i;
const summary = ({ id, name, area, height, corners, openings, capture, updated }) =>
  ({ id, name, area, height, corners: corners.length, openings: openings.length, method: capture?.method, updated });

export async function GET(request) {
  if (!projectId) return error('Room storage is available in Firebase mode.', 503);
  const uid = await sessionUser(request);
  if (!uid) return error('Sign in to access saved rooms.', 401);
  const id = request.nextUrl.searchParams.get('id');
  if (id) {
    if (!idPattern.test(id)) return error('Room scan not found.', 404);
    const scan = await scans(uid).doc(id).get();
    return scan.exists ? Response.json(scan.data()) : error('Room scan not found.', 404);
  }
  const snapshot = await scans(uid).orderBy('updated', 'desc').limit(50).get();
  return Response.json({ scans: snapshot.docs.map(doc => summary(doc.data())) });
}

export async function POST(request) {
  if (!projectId) return error('Room storage is available in Firebase mode.', 503);
  if (!sameOrigin(request)) return error('Open TryFurniture before saving a room.', 403);
  const uid = await sessionUser(request);
  if (!uid) return error('Sign in to save a room.', 401);
  const body = await request.json().catch(() => null);
  const name = typeof body?.name === 'string' ? body.name.trim() : '';
  if (typeof body?.id !== 'string' || !idPattern.test(body.id) || !name || name.length > 100)
    return error('Provide a room ID and a name of up to 100 characters.', 400);
  const { shell, error: problem } = validateShell(body);
  if (problem) return error(problem, 422);
  const capture = body.capture || {};
  const reference = scans(uid).doc(body.id);
  const previous = (await reference.get()).data();
  const scan = {
    ...shell, id: body.id, name,
    capture: {
      method: captureMethods.includes(capture.method) ? capture.method : 'manual',
      platform: ['ios', 'android', 'editor', 'web'].includes(capture.platform) ? capture.platform : 'web',
      device: typeof capture.device === 'string' ? capture.device.slice(0, 80) : '',
    },
    created: previous?.created || Date.now(), updated: Date.now(),
  };
  await reference.set(scan);
  return Response.json(scan);
}
