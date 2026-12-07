import { readFile } from 'node:fs/promises';
import { setTimeout as delay } from 'node:timers/promises';
import { findListings, updateListing } from '../lib/store.mjs';
import { createTask, fetchModel, taskStatus } from '../lib/tripo.mjs';
import { normalizeModel } from '../lib/normalize.mjs';
import { saveMedia } from '../lib/media.mjs';

import { sampleFurniture } from '../lib/samples.mjs';
const waitLimit = 20 * 60 * 1000;
const fail = (status, error, updated, id) => updateListing(id, { status, error, updated });

async function finish(listing, input) {
  const result = await normalizeModel(input, listing);
  await saveMedia(listing.id, 'model.glb', result.bytes, 'model/gltf-binary');
  await updateListing(listing.id, {
    status: 'review', progress: 100, model_dims: JSON.stringify(result.dimensions),
    scale_ok: Number(result.scaleOk), updated: Date.now(), error: null,
  });
}

async function start(listing) {
  const claimed = await updateListing(listing.id, { status: 'uploading', updated: Date.now() }, { status: 'queued' });
  if (!claimed) return;
  if (listing.mode === 'demo' || listing.mode.startsWith('demo:')) {
    const requested = listing.mode.split(':')[1];
    const key = Object.hasOwn(sampleFurniture, requested) ? requested : 'armchair';
    const demoModel = new URL(`../../models/${key}.glb`, import.meta.url);
    try { await finish(listing, await readFile(demoModel)); }
    catch (error) { await fail('failed', error.message, Date.now(), listing.id); }
    return;
  }
  await updateListing(listing.id, { status: 'submitting', updated: Date.now() });
  try {
    const task = await createTask(listing);
    await updateListing(listing.id, { status: 'processing', provider_task: task, updated: Date.now() });
  } catch (error) {
    if (error.definitive) await fail('failed', error.message, Date.now(), listing.id);
    else await fail('submitting', 'Submission could not be confirmed. Check the Tripo dashboard before generating again.', Date.now(), listing.id);
  }
}

async function poll(job) {
  try {
    const task = await taskStatus(job.provider_task);
    if (task.status === 'success') {
      await finish(job, await fetchModel(task.output?.model_url));
      return;
    }
    if (['failed', 'cancelled', 'banned', 'expired'].includes(task.status)) {
      await fail('failed', `Model generation ended (${task.status}).`, Date.now(), job.id);
      return;
    }
    if (Date.now() - job.created < waitLimit) {
      const progress = Number(task.progress);
      if (Number.isFinite(progress)) {
        await updateListing(job.id, { progress: Math.min(99, Math.max(0, Math.round(progress))), updated: Date.now() });
      }
      return;
    }
  } catch (error) {
    if (Date.now() - job.created < waitLimit) {
      console.warn('Model job will be checked again:', job.id, error.message);
      return;
    }
  }
  await fail('failed', 'The model did not finish within the pilot window. Check the Tripo dashboard before submitting again.', Date.now(), job.id);
}

// Uploads can be replayed after a restart. A paid submission with no recorded task ID requires inspection.
let recovered = false;
while (true) {
  try {
    if (!recovered) {
      for (const listing of await findListings('uploading')) {
        await updateListing(listing.id, { status: 'queued' }, { status: 'uploading' });
      }
      for (const listing of await findListings('submitting')) {
        if (!listing.error) await updateListing(listing.id, {
          error: 'Submission was interrupted. Check the Tripo dashboard before generating again.',
        }, { status: 'submitting' });
      }
      recovered = true;
    }
    const [next] = await findListings('queued', 1);
    if (next) await start(next);
    for (const job of await findListings('processing')) await poll(job);
  } catch (error) {
    console.warn('Model worker will retry after a backend error:', error.code || error.message);
    await delay(8000);
  }
  await delay(2000);
}
