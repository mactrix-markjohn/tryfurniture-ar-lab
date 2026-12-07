import { Document, NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { mergeDocuments, unpartition } from '@gltf-transform/functions';
import { firestore } from './firebase-admin.mjs';
import { readMedia } from './media.mjs';
import { getListing, product } from './store.mjs';

export const sharedRooms = () => firestore().collection('sharedRooms');
export const shareId = /^[a-f0-9]{32}$/;

function copyNode(document, source) {
  const copy = document.createNode(source.getName()).setMatrix(source.getMatrix()).setMesh(source.getMesh());
  for (const child of source.listChildren()) copy.addChild(copyNode(document, child));
  return copy;
}

export async function exportRoom(room) {
  const ids = [...new Set(room.items.map(item => item.listingId))];
  const rows = await Promise.all(ids.map(getListing));
  if (rows.some(row => row?.status !== 'published' || !row.scale_ok)) {
    throw new Error('Replace furniture that is no longer available before sharing.');
  }
  const document = new Document();
  const scene = document.createScene(room.name);
  document.getRoot().setDefaultScene(scene);
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
  const sources = new Map();
  let size = 0;
  for (const row of rows) {
    const bytes = await readMedia(row.id, 'model.glb');
    size += bytes.length;
    if (size > 60 * 1024 * 1024) throw new Error('This room exceeds the 60 MB share limit. Try fewer different pieces.');
    const source = await io.readBinary(bytes);
    const sourceScene = source.getRoot().getDefaultScene() || source.getRoot().listScenes()[0];
    const importedScene = mergeDocuments(document, source).get(sourceScene);
    sources.set(row.id, importedScene.listChildren());
    importedScene.dispose();
  }
  for (const item of room.items) {
    // glTFast mirrors the X axis when bringing glTF into Unity's coordinate system.
    const halfYaw = -item.yaw * Math.PI / 360;
    const placement = document.createNode().setTranslation([-item.x, item.y, item.z])
      .setRotation([0, Math.sin(halfYaw), 0, Math.cos(halfYaw)]);
    for (const source of sources.get(item.listingId)) placement.addChild(copyNode(document, source));
    scene.addChild(placement);
  }
  await document.transform(unpartition());
  return { bytes: await io.writeBinary(document), products: rows.map(product) };
}
