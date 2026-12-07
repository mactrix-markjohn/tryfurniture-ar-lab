import { auth } from './firebase-admin.mjs';
import { deviceUser } from './device.mjs';

export const sessionCookie = 'tryfurniture_session';

export function sameOrigin(request) {
  const origin = request.headers.get('origin');
  const url = new URL(request.url);
  const host = request.headers.get('host') || url.host;
  return !origin || origin === `${url.protocol}//${host}`;
}

export async function sessionUser(request) {
  const bearer = request.headers.get('authorization')?.match(/^Bearer (\S+)$/i)?.[1];
  const cookie = request.cookies.get(sessionCookie)?.value;
  try {
    if (bearer?.startsWith('tf_')) return await deviceUser(bearer);
    if (bearer) return (await auth().verifyIdToken(bearer)).uid;
    if (cookie) return (await auth().verifySessionCookie(cookie)).uid;
  } catch (cause) {
    if (!String(cause.code).startsWith('auth/')) throw cause;
  }
  return null;
}
