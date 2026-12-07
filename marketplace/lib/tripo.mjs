import { spawn } from 'node:child_process';
import { join } from 'node:path';
import { mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { dataDir, views } from './config.mjs';
import { cloudMedia, readMedia } from './media.mjs';

const errors = {
  2: 'Tripo rejected the photos or model settings.',
  3: 'Sign in to Tripo in your browser to generate a model.',
  4: 'This Tripo account has insufficient credits for generation.',
  5: 'Tripo could not accept these photos.',
  8: 'Tripo could not find an uploaded photo.',
  9: 'Tripo’s rate limit was reached. Try again shortly.',
  ENOENT: 'The Tripo CLI is unavailable on the marketplace server.',
};

async function tripo(args, timeout = 45000) {
  try {
    const stdout = await new Promise((resolve, reject) => {
      const child = spawn(/* turbopackIgnore: true */ process.env.TRIPO_CLI || 'tripo', [
        ...args, '--json', '--yes', '--quiet', '--no-open',
      ], { stdio: ['ignore', 'pipe', 'ignore'], signal: AbortSignal.timeout(timeout) });
      let output = '';
      child.stdout.setEncoding('utf8');
      child.stdout.on('data', chunk => {
        output += chunk;
        if (output.length > 1024 * 1024) {
          reject(new Error('Tripo returned too much output.'));
          child.kill();
        }
      });
      child.once('error', reject);
      child.once('close', code => {
        if (code === 0) resolve(output);
        else reject(Object.assign(new Error('Tripo command failed.'), { code }));
      });
    });
    return JSON.parse(stdout);
  } catch (cause) {
    const error = new Error(errors[cause.code] || 'Tripo did not return a confirmed response.');
    error.definitive = Object.hasOwn(errors, cause.code);
    throw error;
  }
}

export async function tripoStatus() {
  try {
    const account = await tripo(['balance'], 15000);
    if (!Number.isFinite(account.balance)) return { tripoConnected: false };
    return {
      tripoConnected: true,
      credits: account.balance,
      estimatedCredits: !process.env.TRIPO_MODEL || process.env.TRIPO_MODEL === 'v3.1-20260211' ? 30 : null,
    };
  } catch {
    return { tripoConnected: false };
  }
}

export async function createTask(listing) {
  const photos = JSON.parse(listing.photos);
  const temporary = cloudMedia ? await mkdtemp(join(tmpdir(), 'tryfurniture-photos-')) : null;
  try {
    const inputs = await Promise.all(views.map(async view => {
      const filename = photos[view].filename;
      if (!temporary) return join(dataDir, listing.id, filename);
      const path = join(temporary, filename);
      await writeFile(path, await readMedia(listing.id, filename), { mode: 0o600 });
      return path;
    }));
    const result = await tripo([
      'generate', 'multiview-to-model', ...inputs,
      '--model', process.env.TRIPO_MODEL || 'v3.1-20260211',
      '--param', 'texture=true', '--param', 'pbr=true', '--param', 'face_limit=35000',
      '--name', listing.id, '--no-wait',
    ], 180000);
    if (!result.task_id) throw new Error('Tripo returned no task ID.');
    return result.task_id;
  } finally {
    if (temporary) await rm(temporary, { recursive: true, force: true });
  }
}

export function taskStatus(id) {
  return tripo(['task', 'get', id]);
}

export async function fetchModel(url) {
  if (typeof url !== 'string' || !url.startsWith('https://')) {
    throw new Error('Tripo returned no HTTPS model download.');
  }
  const res = await fetch(url, { signal: AbortSignal.timeout(60000) });
  const limit = 48 * 1024 * 1024;
  if (!res.ok || !res.body || Number(res.headers.get('content-length')) > limit) {
    await res.body?.cancel();
    throw new Error('Could not download the GLB within the 48 MB pilot limit.');
  }
  const chunks = [];
  let size = 0;
  for await (const chunk of res.body) {
    size += chunk.length;
    if (size > limit) throw new Error('The model exceeds the 48 MB pilot limit.');
    chunks.push(chunk);
  }
  return Buffer.concat(chunks, size);
}
