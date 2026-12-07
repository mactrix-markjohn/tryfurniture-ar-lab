import { resolve } from 'node:path';

export const views = ['front', 'left', 'back', 'right'];
export const dataDir = resolve(/* turbopackIgnore: true */ process.env.MARKETPLACE_DATA_DIR || '.data');
export const maxPhoto = 8 * 1024 * 1024;
