import { DatabaseSync } from 'node:sqlite';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { dataDir } from './config.mjs';
import { isCategory } from './catalogue.mjs';
import { firestore, projectId } from './firebase-admin.mjs';

let database;

export function db() {
  if (database) return database;
  mkdirSync(dataDir, { recursive: true });
  database = new DatabaseSync(join(dataDir, 'marketplace.sqlite'));
  database.exec(`
    PRAGMA busy_timeout = 5000;
    PRAGMA journal_mode = WAL;
    CREATE TABLE IF NOT EXISTS listings (
      id TEXT PRIMARY KEY, name TEXT NOT NULL, seller TEXT NOT NULL, description TEXT NOT NULL, category TEXT,
      price_kobo INTEGER NOT NULL, width_cm REAL NOT NULL, height_cm REAL NOT NULL, depth_cm REAL NOT NULL,
      mode TEXT NOT NULL, photos TEXT NOT NULL, status TEXT NOT NULL, progress INTEGER NOT NULL DEFAULT 0,
      provider_task TEXT, error TEXT, model_dims TEXT, scale_ok INTEGER NOT NULL DEFAULT 0,
      created INTEGER NOT NULL, updated INTEGER NOT NULL
    );
  `);
  database.exec('BEGIN IMMEDIATE');
  try {
    if (!database.prepare('PRAGMA table_info(listings)').all().some(column => column.name === 'category')) {
      database.exec('ALTER TABLE listings ADD COLUMN category TEXT');
    }
    database.exec('COMMIT');
  } catch (error) {
    database.exec('ROLLBACK');
    database.close();
    database = undefined;
    throw error;
  }
  return database;
}

const listings = () => firestore().collection('listings');

export async function getListing(id) {
  if (projectId) return (await listings().doc(id).get()).data();
  return db().prepare('SELECT * FROM listings WHERE id = ?').get(id);
}

export async function findListings(status, limit = 100) {
  const direction = status === 'published' ? 'DESC' : 'ASC';
  const field = direction === 'DESC' ? 'updated' : 'created';
  if (projectId) {
    const result = await listings().where('status', '==', status)
      .orderBy(field, direction.toLowerCase()).limit(limit).get();
    return result.docs.map(doc => doc.data());
  }
  return db().prepare(`SELECT * FROM listings WHERE status = ? ORDER BY ${field} ${direction} LIMIT ?`).all(status, limit);
}

export async function ownerListings(owner) {
  if (!projectId) return db().prepare('SELECT * FROM listings ORDER BY updated DESC LIMIT 100').all();
  const snapshot = await listings().where('owner', '==', owner).get();
  return snapshot.docs.map(doc => doc.data()).sort((a, b) => b.updated - a.updated).slice(0, 100);
}

export async function insertListing(row) {
  if (projectId) {
    await listings().doc(row.id).create(row);
    return;
  }
  const { owner, ...localRow } = row;
  const columns = Object.keys(localRow);
  db().prepare(`INSERT INTO listings (${columns.join(',')}) VALUES (${columns.map(() => '?').join(',')})`)
    .run(...Object.values(localRow));
}

export async function updateListing(id, changes, { status, owner } = {}) {
  if (projectId) {
    const reference = listings().doc(id);
    return firestore().runTransaction(async transaction => {
      const row = (await transaction.get(reference)).data();
      if (!row || (status && row.status !== status) || (owner && row.owner !== owner)) return false;
      transaction.update(reference, changes);
      return true;
    });
  }
  const constraints = [id];
  let filter = 'id = ?';
  if (status) { filter += ' AND status = ?'; constraints.push(status); }
  const columns = Object.keys(changes).map(key => `${key} = ?`).join(',');
  return Boolean(db().prepare(`UPDATE listings SET ${columns} WHERE ${filter}`)
    .run(...Object.values(changes), ...constraints).changes);
}

export function product(row) {
  const demo = row.mode === 'demo' || row.mode.startsWith('demo:');
  const sample = demo ? row.mode.split(':')[1] || 'armchair' : null;
  const sampleCategory = { armchair: 'chairs', sofa: 'sofas', table: 'tables' };
  const hasSampleArt = Object.hasOwn(sampleCategory, sample);
  return {
    id: row.id, name: row.name, seller: row.seller, description: row.description,
    priceKobo: row.price_kobo, widthCm: row.width_cm, heightCm: row.height_cm, depthCm: row.depth_cm,
    category: isCategory(row.category) ? row.category : hasSampleArt ? sampleCategory[sample] : null,
    posterUrl: hasSampleArt ? `/storefront/${sample}.webp` : null,
    demo, arReady: Boolean(row.scale_ok && row.status === 'published'),
    modelUrl: row.model_dims ? `/api/listings/${row.id}/model` : null,
  };
}

export function review(row) {
  return {
    ...product(row), status: row.status, progress: row.progress, error: row.error,
    scaleChecked: Boolean(row.scale_ok),
    modelDimensionsCm: row.model_dims ? JSON.parse(row.model_dims) : null,
    photos: Object.keys(JSON.parse(row.photos)).map(view => ({
      view, url: `/api/listings/${row.id}/photo/${view}`,
    })),
  };
}
