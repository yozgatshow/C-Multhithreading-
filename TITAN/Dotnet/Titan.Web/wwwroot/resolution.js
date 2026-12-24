/** Finer than this cannot be seen on a phone but costs time, pixels per CSS pixel. */
const FINEST = 2.5;
const COARSEST = 1;

/** Frames longer than this look jerky, s. */
const SLOW_FRAME = 1 / 45;

/** Frames per measurement. */
const FRAMES = 40;

/**
 * Chooses the resolution of the picture. It starts fine and gets coarser as long as drawing cannot keep up. If that does not make the
 * frames shorter, something else holds them up, such as the low power mode of the phone; then the finer setting comes back for good.
 */
export class Resolution {
  constructor() {
    this.pixelRatio = Math.min(FINEST, window.devicePixelRatio);
    this.frames = [];
    /** Resolution and typical frame before the last step down, as long as its effect is not known. */
    this.before = null;
    this.isSettled = false;
  }

  /**
   * @param elapsed Length of the last frame, s.
   * @param isDrawn False when the picture did not change, so the frame says nothing about drawing.
   * @returns True when the resolution has changed.
   */
  follow(elapsed, isDrawn) {
    if (this.isSettled || !isDrawn) {
      this.frames = [];
      return false;
    }
    this.frames.push(elapsed);
    if (this.frames.length < FRAMES) {
      return false;
    }

    const typical = this.frames.sort((a, b) => a - b)[FRAMES / 2];
    this.frames = [];
    if (this.before && typical > 0.85 * this.before.typical) {
      this.pixelRatio = this.before.pixelRatio;
      this.isSettled = true;
      return true;
    }
    this.before = null;
    if (typical < SLOW_FRAME || this.pixelRatio <= COARSEST) {
      return false;
    }
    this.before = { typical, pixelRatio: this.pixelRatio };
    this.pixelRatio = Math.max(COARSEST, 0.75 * this.pixelRatio);
    return true;
  }
}
