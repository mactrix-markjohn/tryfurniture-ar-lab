'use client';

import { getApps, initializeApp } from 'firebase/app';
import {
  browserPopupRedirectResolver, connectAuthEmulator, getAuth, initializeAuth, inMemoryPersistence,
} from 'firebase/auth';

export function firebaseClient(configuration) {
  const existing = getApps().find(app => app.name === 'tryfurniture');
  if (existing) return getAuth(existing);
  const { emulator, ...config } = configuration;
  const client = initializeAuth(initializeApp(config, 'tryfurniture'), {
    persistence: inMemoryPersistence,
    popupRedirectResolver: browserPopupRedirectResolver,
  });
  if (emulator) connectAuthEmulator(client, emulator, { disableWarnings: true });
  return client;
}
