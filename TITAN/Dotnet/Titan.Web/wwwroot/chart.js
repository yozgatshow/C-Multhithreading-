/** Length of the time axis and distance between two of its labels, s. */
const TIME_SPAN = 10;
const TIME_STEP = 2;

/** The value axis has as many labels as fit at this distance, px, but never more intervals than this. */
const LABEL_DISTANCE = 17;
const MAX_INTERVALS = 4;

/** Values per sample in Workbench.ReadSamples. */
const SAMPLE_WIDTH = 5;

/** Room around the plot for the labels, px. */
const MARGIN = { left: 36, right: 8, top: 8, bottom: 18 };

/**
 * The last ten seconds of a signal, solid, together with the value it should have, dashed. Touching the chart shows the numbers of that
 * moment.
 */
export class Chart {
  /**
   * @param signal Which value of a sample to draw, @param reference and which one to compare it with.
   * @param smallestSpan The value axis never shows less, so that a resting signal looks at rest.
   */
  constructor(workbench, { color, signal, signalName, reference, referenceName, unit, decimals, smallestSpan }) {
    this.workbench = workbench;
    this.signal = signal;
    this.reference = reference;
    this.unit = unit;
    this.decimals = decimals;
    this.smallestSpan = smallestSpan;
    this.pointer = null;

    this.element = document.createElement('figure');
    this.element.className = 'chart';
    this.element.style.setProperty('--signal', color);
    this.element.innerHTML = `
      <figcaption>
        <span class="series"><i class="key"></i><span data-text="${signalName}"></span> <b></b></span>
        <span class="series"><i class="key key--reference"></i><span data-text="${referenceName}"></span> <b></b></span>
        <span class="chart-time"></span>
      </figcaption>
      <canvas></canvas>`;
    [this.signalText, this.referenceText] = this.element.querySelectorAll('b');
    this.timeText = this.element.querySelector('.chart-time');
    this.canvas = this.element.querySelector('canvas');

    const point = event => {
      this.pointer = event.offsetX;
      this.draw(this.samples);
    };
    const leave = () => {
      this.pointer = null;
      this.draw(this.samples);
    };
    this.canvas.addEventListener('pointerdown', point);
    this.canvas.addEventListener('pointermove', point);
    for (const type of ['pointerup', 'pointercancel', 'pointerleave']) {
      this.canvas.addEventListener(type, leave);
    }
  }

  /** @param samples The recording as Workbench.ReadSamples returns it, never empty. */
  draw(samples) {
    this.samples = samples;
    const width = this.canvas.clientWidth;
    const height = this.canvas.clientHeight;
    if (!samples || width === 0) {
      return;
    }

    const ratio = window.devicePixelRatio;
    if (this.canvas.width !== Math.round(width * ratio) || this.canvas.height !== Math.round(height * ratio)) {
      this.canvas.width = Math.round(width * ratio);
      this.canvas.height = Math.round(height * ratio);
    }
    const context = this.canvas.getContext('2d');
    context.setTransform(ratio, 0, 0, ratio, 0, 0);
    context.clearRect(0, 0, width, height);

    const count = samples.length / SAMPLE_WIDTH;
    const at = (index, value) => samples[index * SAMPLE_WIDTH + value];
    const start = Math.max(0, at(count - 1, 0) - TIME_SPAN);
    const plotWidth = width - MARGIN.left - MARGIN.right;
    const plotHeight = height - MARGIN.top - MARGIN.bottom;
    const [minimum, step, intervals] = this.fitAxis(samples, Math.min(MAX_INTERVALS, Math.max(2, Math.floor(plotHeight / LABEL_DISTANCE))));
    const x = time => MARGIN.left + ((time - start) / TIME_SPAN) * plotWidth;
    const y = value => MARGIN.top + (1 - (value - minimum) / (intervals * step)) * plotHeight;

    const colors = getComputedStyle(this.element);
    context.font = `11px ${colors.fontFamily}`;
    context.fillStyle = colors.getPropertyValue('--text-muted');
    context.strokeStyle = colors.getPropertyValue('--line');
    context.lineWidth = 1;
    context.textBaseline = 'middle';
    context.textAlign = 'right';
    const decimals = Math.max(0, -Math.floor(Math.log10(step) + 1e-9));
    for (let i = 0; i <= intervals; i++) {
      const value = minimum + i * step;
      context.fillText(this.workbench.FormatNumber(value, decimals), MARGIN.left - 6, y(value));
      line(context, [[MARGIN.left, y(value)], [width - MARGIN.right, y(value)]]);
    }
    context.textAlign = 'center';
    for (let time = Math.ceil(start / TIME_STEP - 1e-9) * TIME_STEP; time <= start + TIME_SPAN + 1e-9; time += TIME_STEP) {
      context.fillText(`${time} s`, Math.min(x(time), width - 12), height - 7);
    }

    const curve = value => Array.from({ length: count }, (_, i) => [x(at(i, 0)), y(at(i, value))]);
    context.lineJoin = 'round';
    context.strokeStyle = colors.getPropertyValue('--reference');
    context.lineWidth = 1.5;
    context.setLineDash([5, 3]);
    line(context, curve(this.reference));
    context.strokeStyle = colors.getPropertyValue('--signal');
    context.lineWidth = 2;
    context.setLineDash([]);
    line(context, curve(this.signal));

    const shown = this.pointer === null ? count - 1 : this.findSample(samples, start + ((this.pointer - MARGIN.left) / plotWidth) * TIME_SPAN);
    if (this.pointer !== null) {
      context.strokeStyle = colors.getPropertyValue('--reference');
      context.lineWidth = 1;
      line(context, [[x(at(shown, 0)), MARGIN.top], [x(at(shown, 0)), height - MARGIN.bottom]]);
    }
    dot(context, x(at(shown, 0)), y(at(shown, this.signal)), colors);

    this.signalText.textContent = this.describe(at(shown, this.signal));
    this.referenceText.textContent = this.describe(at(shown, this.reference));
    this.timeText.textContent = this.pointer === null ? '' : `${this.workbench.FormatNumber(at(shown, 0), 2)} s`;
  }

  describe(value) {
    return this.workbench.FormatNumber(value, this.decimals) + this.unit;
  }

  fitAxis(samples, maxIntervals) {
    let lowest = Infinity;
    let highest = -Infinity;
    for (let i = 0; i < samples.length; i += SAMPLE_WIDTH) {
      lowest = Math.min(lowest, samples[i + this.signal], samples[i + this.reference]);
      highest = Math.max(highest, samples[i + this.signal], samples[i + this.reference]);
    }
    return this.workbench.FitAxis(lowest, highest, this.smallestSpan, maxIntervals);
  }

  /** The samples are evenly spaced, so the index follows from the time. */
  findSample(samples, time) {
    const last = samples.length / SAMPLE_WIDTH - 1;
    const first = samples[0];
    const span = samples[last * SAMPLE_WIDTH] - first;
    return span > 0 ? Math.round(Math.min(1, Math.max(0, (time - first) / span)) * last) : last;
  }
}

function line(context, points) {
  context.beginPath();
  points.forEach(([x, y]) => context.lineTo(x, y));
  context.stroke();
}

/** A rim in the colour of the background sets the dot apart from the lines. */
function dot(context, x, y, colors) {
  for (const [radius, color] of [[6, '--surface'], [4, '--signal']]) {
    context.fillStyle = colors.getPropertyValue(color);
    context.beginPath();
    context.arc(x, y, radius, 0, 2 * Math.PI);
    context.fill();
  }
}
