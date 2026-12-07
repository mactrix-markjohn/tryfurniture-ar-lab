import { mkdir, readFile, rename, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { bucket } from './firebase-admin.mjs';
import { dataDir } from './config.mjs';

export const cloudMedia = Boolean(process.env.FIREBASE_STORAGE_BUCKET);
const objectName = (id, filename) => `listings/${id}/${filename}`;

export async function saveMedia(id, filename, bytes, contentType) {
  if (cloudMedia) {
    await bucket().file(objectName(id, filename)).save(bytes, {
      resumable: false,
      metadata: { contentType, cacheControl: 'private, no-store' },
    });
    return;
  }
  const folder = join(dataDir, id);
  await mkdir(folder, { recursive: true });
  const destination = join(folder, filename);
  await writeFile(destination + '.part', bytes);
  await rename(destination + '.part', destination);
}

export async function readMedia(id, filename) {
  if (cloudMedia) return (await bucket().file(objectName(id, filename)).download())[0];
  return readFile(join(dataDir, id, filename));
}

export async function removeMedia(id, filenames) {
  if (cloudMedia) {
    await Promise.all(filenames.map(filename => bucket().file(objectName(id, filename)).delete({ ignoreNotFound: true })));
    return;
  }
  await rm(join(dataDir, id), { recursive: true, force: true });
}
