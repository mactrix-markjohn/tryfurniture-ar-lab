// A room shell is the measured architecture of one room: a closed floor outline,
// one wall per outline edge (straight or curved), and doors, windows and plain openings.
//
// Coordinates are metres in the room frame, the same frame as saved layout items:
// the floor is y = 0, x and z run across the floor (Unity, left-handed). Wall i joins
// corners[i] to corners[(i + 1) % n]. A wall's bulge is the signed sagitta of its arc:
// 0 is straight, positive bows to the left of the from → to direction. Opening offsets
// are distances along the wall (along the arc for curved walls) to the opening's centre.

export const shellVersion = 1;
export const openingTypes = ['door', 'window', 'opening'];
export const captureMethods = ['trace', 'roomplan', 'manual'];

const limits = { corners: 64, openings: 64, extent: 50 };
const id = /^[a-z0-9_-]{1,24}$/i;
const finite = value => typeof value === 'number' && Number.isFinite(value);
// Values from the app are 32-bit floats, so 1.8 can arrive as 1.7999999523; allow a hair of slack at the limits.
const slack = 1e-4;
const within = (value, min, max) => finite(value) && value >= min - slack && value <= max + slack;

function arc(chord, bulge) {
  const s = Math.abs(bulge);
  const radius = (chord * chord / 4 + s * s) / (2 * s);
  const half = Math.asin(Math.min(1, chord / (2 * radius)));
  return { radius, angle: s > radius ? 2 * Math.PI - 2 * half : 2 * half };
}

export function arcLength(chord, bulge) {
  if (Math.abs(bulge) < 1e-4) return chord;
  const { radius, angle } = arc(chord, bulge);
  return radius * angle;
}

// Points along a wall from its start to its end, including both ends.
export function sampleWall(from, to, bulge, step = 0.15) {
  const chord = Math.hypot(to.x - from.x, to.z - from.z);
  if (Math.abs(bulge) < 1e-4 || chord < 1e-6) return [from, to];
  const { radius, angle } = arc(chord, bulge);
  const count = Math.max(8, Math.ceil(radius * angle / step));
  const mid = { x: (from.x + to.x) / 2, z: (from.z + to.z) / 2 };
  const left = { x: -(to.z - from.z) / chord, z: (to.x - from.x) / chord };
  const sign = Math.sign(bulge);
  const offset = Math.abs(bulge) - radius; // the centre sits this far from the chord, towards the bulge
  const centre = { x: mid.x + left.x * sign * offset, z: mid.z + left.z * sign * offset };
  const start = Math.atan2(from.z - centre.z, from.x - centre.x);
  const end = Math.atan2(to.z - centre.z, to.x - centre.x);
  let sweep = end - start;
  // Sweep through the side the wall bulges towards.
  const midAngle = Math.atan2(mid.z + left.z * bulge - centre.z, mid.x + left.x * bulge - centre.x);
  const normalise = value => ((value % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
  sweep = normalise(sweep);
  if (normalise(midAngle - start) > sweep) sweep -= 2 * Math.PI;
  const points = [];
  for (let i = 0; i <= count; i++) {
    const a = start + sweep * i / count;
    points.push({ x: centre.x + radius * Math.cos(a), z: centre.z + radius * Math.sin(a) });
  }
  points[0] = from;
  points[count] = to;
  return points;
}

function segmentsCross(a, b, c, d) {
  const orient = (p, q, r) => Math.sign((q.x - p.x) * (r.z - p.z) - (q.z - p.z) * (r.x - p.x));
  return orient(a, b, c) * orient(a, b, d) < 0 && orient(c, d, a) * orient(c, d, b) < 0;
}

function polygonArea(points) {
  let area = 0;
  for (let i = 0; i < points.length; i++) {
    const a = points[i];
    const b = points[(i + 1) % points.length];
    area += a.x * b.z - b.x * a.z;
  }
  return Math.abs(area) / 2;
}

// Returns { shell } with a clean copy of the input, or { error } explaining the first problem.
export function validateShell(input) {
  if (!input || typeof input !== 'object') return { error: 'Provide a room shell.' };
  const { corners, walls, openings = [], height } = input;
  if (!Array.isArray(corners) || corners.length < 3 || corners.length > limits.corners)
    return { error: `A room needs between 3 and ${limits.corners} corners.` };
  if (!within(height, 1.8, 6)) return { error: 'Ceiling height must be between 1.8 and 6 metres.' };
  const seen = new Set();
  const cleanCorners = [];
  for (const corner of corners) {
    if (!corner || !id.test(corner.id) || seen.has(corner.id)
      || !within(corner.x, -limits.extent, limits.extent) || !within(corner.z, -limits.extent, limits.extent))
      return { error: 'Every corner needs a unique ID and a position within 50 metres.' };
    seen.add(corner.id);
    cleanCorners.push({ id: corner.id, x: corner.x, z: corner.z });
  }
  if (!Array.isArray(walls) || walls.length !== corners.length)
    return { error: 'A room needs one wall for each corner.' };
  const cleanWalls = [];
  const lengths = new Map();
  for (let i = 0; i < walls.length; i++) {
    const wall = walls[i];
    const from = cleanCorners[i];
    const to = cleanCorners[(i + 1) % cleanCorners.length];
    if (!wall || !id.test(wall.id) || seen.has(wall.id) || wall.from !== from.id || wall.to !== to.id)
      return { error: 'Each wall must join two neighbouring corners in order.' };
    seen.add(wall.id);
    const chord = Math.hypot(to.x - from.x, to.z - from.z);
    const bulge = wall.bulge ?? 0;
    const wallHeight = wall.height ?? height;
    const thickness = wall.thickness ?? 0.12;
    if (chord < 0.1) return { error: 'Walls must be at least 10 centimetres long.' };
    if (!within(bulge, -chord, chord)) return { error: 'A curved wall cannot bow out further than its own length.' };
    if (!within(wallHeight, 1.8, 6) || !within(thickness, 0.03, 0.6))
      return { error: 'Wall heights must be 1.8–6 m and thicknesses 3–60 cm.' };
    cleanWalls.push({ id: wall.id, from: from.id, to: to.id, height: wallHeight, thickness, bulge });
    lengths.set(wall.id, { length: arcLength(chord, bulge), height: wallHeight });
  }
  for (let i = 0; i < cleanCorners.length; i++) {
    for (let j = i + 2; j < cleanCorners.length; j++) {
      if (i === 0 && j === cleanCorners.length - 1) continue;
      const n = cleanCorners.length;
      if (segmentsCross(cleanCorners[i], cleanCorners[(i + 1) % n], cleanCorners[j], cleanCorners[(j + 1) % n]))
        return { error: 'The floor outline crosses itself. Move a corner and try again.' };
    }
  }
  if (!Array.isArray(openings) || openings.length > limits.openings)
    return { error: `A room can have up to ${limits.openings} doors and windows.` };
  const cleanOpenings = [];
  for (const opening of openings) {
    const wall = lengths.get(opening?.wall);
    if (!opening || !id.test(opening.id) || seen.has(opening.id) || !wall || !openingTypes.includes(opening.type))
      return { error: 'Every door or window needs a unique ID, a wall, and a type.' };
    seen.add(opening.id);
    const sill = opening.type === 'door' ? 0 : opening.sill ?? 0;
    const { offset, width, height: openingHeight } = opening;
    if (!within(width, 0.2, wall.length) || !within(offset, width / 2 - 0.01, wall.length - width / 2 + 0.01)
      || !within(openingHeight, 0.2, wall.height) || !within(sill, 0, wall.height - openingHeight + 0.01))
      return { error: 'A door or window does not fit on its wall. Check its width, height and position.' };
    cleanOpenings.push({ id: opening.id, wall: opening.wall, type: opening.type, offset, width, height: openingHeight, sill });
  }
  const outline = cleanWalls.flatMap((wall, i) => sampleWall(cleanCorners[i],
    cleanCorners[(i + 1) % cleanCorners.length], wall.bulge).slice(0, -1));
  return {
    shell: {
      version: shellVersion, height, corners: cleanCorners, walls: cleanWalls, openings: cleanOpenings,
      area: Math.round(polygonArea(outline) * 100) / 100,
    },
  };
}
