import { randomUUID } from 'node:crypto';
import { exportRoom, sharedRooms } from '../../../lib/shared-room.mjs';
import { saveMedia, removeMedia } from '../../../lib/media.mjs';
import { firestore, projectId } from '../../../lib/firebase-admin.mjs';
import { sameOrigin, sessionUser } from '../../../lib/session.mjs';
import { getListing } from '../../../lib/store.mjs';

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

const rooms = uid => firestore().collection('designers').doc(uid).collection('rooms');
const error = (message, status) => Response.json({ error: message }, { status });
const idPattern = /^[a-f0-9-]{36}$/i;

export async function GET(request) {
  if (!projectId) return error('Room storage is available in Firebase mode.', 503);
  const uid = await sessionUser(request);
  if (!uid) return error('Sign in to access saved rooms.', 401);
  const id = request.nextUrl.searchParams.get('id');
  if (id) {
    if (!idPattern.test(id)) return error('Room not found.', 404);
    const room = await rooms(uid).doc(id).get();
    return room.exists ? Response.json(room.data()) : error('Room not found.', 404);
  }
  const snapshot = await rooms(uid).orderBy('updated', 'desc').limit(50).get();
  return Response.json({ rooms: snapshot.docs.map(doc => doc.data()) });
}

export async function POST(request) {
  if (!projectId) return error('Room storage is available in Firebase mode.', 503);
  if (!sameOrigin(request)) return error('Open TryFurniture before saving a room.', 403);
  const uid = await sessionUser(request);
  if (!uid) return error('Sign in to save a room.', 401);
  const { id, name, items, action, scanId } = await request.json().catch(() => ({})) || {};
  if (action === 'share') {
    if (typeof id !== 'string' || !idPattern.test(id)) return error('Room not found.', 404);
    const room = (await rooms(uid).doc(id).get()).data();
    if (!room) return error('Save the room before sharing.', 404);
    const snapshotId = randomUUID().replaceAll('-', '');
    try {
      const { bytes, products } = await exportRoom(room);
      await saveMedia(snapshotId, 'room.glb', bytes, 'model/gltf-binary');
      await sharedRooms().doc(snapshotId).create({
        name: room.name, items: room.items, products, owner: uid, revision: room.updated, created: Date.now(),
      });
      return Response.json({ url: `/shared/${snapshotId}` });
    } catch (cause) {
      console.error('Room export failed:', cause.message);
      await removeMedia(snapshotId, ['room.glb']).catch(() => {});
      return error(cause.message.startsWith('Replace furniture') || cause.message.startsWith('This room exceeds')
        ? cause.message : 'The room preview could not be created. Try again.', 422);
    }
  }
  const title = typeof name === 'string' ? name.trim() : '';
  if (!title || title.length > 100 || typeof id !== 'string' || !idPattern.test(id)
    || !Array.isArray(items) || items.length < 1 || items.length > 50) {
    return error('Provide a room name, a room ID, and up to 50 placed pieces.', 400);
  }
  if (items.some(item => !item || typeof item.listingId !== 'string' || !idPattern.test(item.listingId)
    || ![item.x, item.y, item.z, item.yaw].every(Number.isFinite)
    || [item.x, item.y, item.z].some(value => Math.abs(value) > 100) || Math.abs(item.yaw) > 360)) {
    return error('Every piece needs a listing and a valid room-relative position and rotation.', 400);
  }
  const reference = rooms(uid).doc(id);
  const previous = (await reference.get()).data();
  const existing = new Set(previous?.items.map(item => item.listingId));
  const added = [...new Set(items.map(item => item.listingId))].filter(listingId => !existing.has(listingId));
  const listings = await Promise.all(added.map(getListing));
  if (listings.some(row => !row?.scale_ok || row.status !== 'published')) {
    return error('Only published, AR-ready listings can be added to a room.', 422);
  }
  if (scanId !== undefined && scanId !== null && scanId !== '') {
    if (typeof scanId !== 'string' || !idPattern.test(scanId)
      || !(await firestore().collection('designers').doc(uid).collection('scans').doc(scanId).get()).exists)
      return error('The room scan for this layout was not found.', 404);
  }
  const room = {
    id, name: title, items: items.map(({ listingId, x, y, z, yaw }) => ({ listingId, x, y, z, yaw })),
    ...(scanId ? { scanId } : previous?.scanId ? { scanId: previous.scanId } : {}), updated: Date.now(),
  };
  await reference.set(room);
  return Response.json(room);
}
