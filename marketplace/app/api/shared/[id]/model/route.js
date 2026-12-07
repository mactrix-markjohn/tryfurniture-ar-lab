import { projectId } from '../../../../../lib/firebase-admin.mjs';
import { readMedia } from '../../../../../lib/media.mjs';
import { sharedRooms, shareId } from '../../../../../lib/shared-room.mjs';

export const runtime = 'nodejs';

export async function GET(_request, { params }) {
  const { id } = await params;
  if (!projectId || !shareId.test(id) || !(await sharedRooms().doc(id).get()).exists) {
    return new Response(null, { status: 404 });
  }
  try {
    return new Response(await readMedia(id, 'room.glb'), {
      headers: { 'Content-Type': 'model/gltf-binary', 'Cache-Control': 'public, max-age=300' },
    });
  } catch {
    return new Response(null, { status: 404 });
  }
}
