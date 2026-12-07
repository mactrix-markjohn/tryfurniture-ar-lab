import { createHash } from 'node:crypto';
import { firestore } from './firebase-admin.mjs';

export const pairingId = /^[a-f0-9]{32}$/;
const tokenPattern = /^tf_[a-f0-9]{64}$/;
export const pairings = () => firestore().collection('devicePairings');
export const deviceSessions = () => firestore().collection('deviceSessions');
export const tokenHash = token => createHash('sha256').update(token).digest('hex');
export const validToken = token => typeof token === 'string' && tokenPattern.test(token);

export async function deviceUser(token) {
  if (!validToken(token)) return null;
  const session = (await deviceSessions().doc(tokenHash(token)).get()).data();
  return session?.expires > Date.now() ? session.uid : null;
}
