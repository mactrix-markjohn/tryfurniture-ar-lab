import { getApps, initializeApp } from 'firebase-admin/app';
import { getAuth } from 'firebase-admin/auth';
import { getFirestore } from 'firebase-admin/firestore';
import { getStorage } from 'firebase-admin/storage';

export const projectId = process.env.FIREBASE_PROJECT_ID;

function app() {
  return getApps()[0] || initializeApp({ projectId });
}

export const firestore = () => getFirestore(app());
export const auth = () => getAuth(app());
export const bucket = () => getStorage(app()).bucket(process.env.FIREBASE_STORAGE_BUCKET);
