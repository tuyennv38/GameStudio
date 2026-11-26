// Coordinate convention.
// Gameplay space (identical to Unity): x = right, y = up, z = forward (run direction).
// three.js is right-handed with the camera looking down -Z, so the view layer maps
//   three = (x, y, -z)
// This is the ONLY place where the flip happens. In Unity no conversion is needed.
export function toThree(x, y, z) {
  return [x, y, -z];
}
export function setThree(obj3d, x, y, z) {
  obj3d.position.set(x, y, -z);
}
