/** Two taps within this time and distance count as a double tap. */
const DOUBLE_TAP_MS = 320;
const TAP_DISTANCE = 12;

/** How much a step of the mouse wheel enlarges the picture. */
const WHEEL_ZOOM = 0.0012;

/**
 * Turns touches on the picture into camera movements: one finger turns, two fingers zoom and move, two quick taps go home. With a mouse,
 * dragging turns, Shift or the middle button moves and the wheel zooms, as on the desktop.
 */
export function followGestures(element, { turn, move, magnify, goHome }) {
  const fingers = new Map();
  let tap = null;
  let lastTap = null;

  element.addEventListener('pointerdown', event => {
    element.setPointerCapture(event.pointerId);
    fingers.set(event.pointerId, { x: event.clientX, y: event.clientY });
    tap = fingers.size === 1 ? { x: event.clientX, y: event.clientY, time: event.timeStamp } : null;
    event.preventDefault();
  });

  element.addEventListener('pointermove', event => {
    const before = fingers.get(event.pointerId);
    if (!before) {
      return;
    }
    const now = { x: event.clientX, y: event.clientY };
    const right = now.x - before.x;
    const down = now.y - before.y;
    fingers.set(event.pointerId, now);
    if (fingers.size === 1) {
      if (event.shiftKey || event.buttons === 4) {
        move(right, down);
      } else {
        turn(right, down);
      }
    } else if (fingers.size === 2) {
      const other = [...fingers].find(([id]) => id !== event.pointerId)[1];
      magnify(distance(now, other) / Math.max(1, distance(before, other)));
      // The point between the fingers moves half as far as this finger.
      move(0.5 * right, 0.5 * down);
    }
  });

  const lift = event => {
    fingers.delete(event.pointerId);
    const isTap = event.type === 'pointerup' && tap && distance(tap, { x: event.clientX, y: event.clientY }) < TAP_DISTANCE;
    if (!isTap) {
      return;
    }
    if (lastTap && event.timeStamp - lastTap.time < DOUBLE_TAP_MS && distance(tap, lastTap) < 2 * TAP_DISTANCE) {
      goHome();
      lastTap = null;
    } else {
      lastTap = { ...tap, time: event.timeStamp };
    }
  };
  element.addEventListener('pointerup', lift);
  element.addEventListener('pointercancel', lift);

  element.addEventListener('wheel', event => {
    magnify(Math.exp(-event.deltaY * WHEEL_ZOOM));
    event.preventDefault();
  }, { passive: false });
}

const distance = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
