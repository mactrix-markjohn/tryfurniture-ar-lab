import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const command = process.argv[2];
const host = process.env.MARKETPLACE_HOST || '127.0.0.1';
const port = process.env.PORT || '3000';
const next = fileURLToPath(new URL('../node_modules/next/dist/bin/next', import.meta.url));
const env = process.argv.includes('--firebase') ? {
  ...process.env,
  FIREBASE_PROJECT_ID: 'demo-tryfurniture',
  FIREBASE_AUTH_EMULATOR_HOST: '127.0.0.1:9099',
  FIRESTORE_EMULATOR_HOST: '127.0.0.1:8080',
  FIREBASE_STORAGE_BUCKET: '',
  MARKETPLACE_DATA_DIR: process.env.MARKETPLACE_DATA_DIR || '.data/firebase',
} : process.env;
const worker = spawn(process.execPath, ['--env-file-if-exists=.env.local', 'scripts/worker.mjs'], { stdio: 'inherit', env });
const server = spawn(process.execPath, [next, command, '--hostname', host, '--port', port], { stdio: 'inherit', env });

for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => {
  worker.kill(signal);
  server.kill(signal);
});
server.on('exit', code => {
  worker.kill();
  process.exitCode = code || 0;
});
worker.on('exit', code => {
  if (code) console.error('The model worker stopped. Restart the marketplace to resume processing.');
});
