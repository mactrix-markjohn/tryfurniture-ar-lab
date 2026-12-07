import { getBounds, NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';

const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);

export async function normalizeModel(bytes, listing) {
  const document = await io.readBinary(bytes);
  const root = document.getRoot();
  const scene = root.getDefaultScene() || root.listScenes()[0];
  if (!scene) throw new Error('The generated GLB has no scene.');
  const { min, max } = getBounds(scene);
  const span = max.map((edge, i) => edge - min[i]);
  if (span.some(distance => !Number.isFinite(distance) || distance <= 0)) {
    throw new Error('The generated GLB has invalid dimensions.');
  }
  const expected = [listing.width_cm, listing.height_cm, listing.depth_cm];
  const meters = expected[0] / 100 / span[0];
  const actual = span.map(value => value * meters * 100);
  const scaleOk = actual.every((value, i) => Math.abs(value - expected[i]) / expected[i] <= 0.10);
  const offset = [-(min[0] + max[0]) / 2, -min[1], -(min[2] + max[2]) / 2];
  const wrapper = document.createNode('TryFurniture floor origin')
    .setScale([meters, meters, meters]).setTranslation(offset.map(value => value * meters));
  for (const child of scene.listChildren()) {
    scene.removeChild(child);
    wrapper.addChild(child);
  }
  scene.addChild(wrapper);
  root.setDefaultScene(scene);
  return { bytes: await io.writeBinary(document), dimensions: actual.map(x => Number(x.toFixed(1))), scaleOk };
}
