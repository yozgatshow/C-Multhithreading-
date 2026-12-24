/** A finger has to move this far sideways before the value follows, so scrolling the panel changes nothing. */
const DRAG_START = 4;

/** Holding − or + repeats the step: first pause and then the interval, ms. */
const REPEAT_DELAY = 400;
const REPEAT_INTERVAL = 60;

/**
 * One value of the design as a bar. Dragging sideways anywhere on it changes the value by as much as the finger moves; the buttons at its
 * ends change it by the smallest step.
 */
export class ParameterBar {
  /** @param change Gets the wanted value and returns the accepted one. */
  constructor(name, [minimum, maximum, step], change) {
    this.name = name;
    this.minimum = minimum;
    this.maximum = maximum;
    this.step = step;
    this.change = change;

    this.element = document.createElement('div');
    this.element.className = 'parameter';
    this.element.innerHTML = `
      <button class="parameter-step">−</button>
      <div class="parameter-bar" role="slider" tabindex="0" aria-valuemin="${minimum}" aria-valuemax="${maximum}">
        <div class="parameter-fill"></div><span class="parameter-name"></span><span class="parameter-value"></span>
      </div>
      <button class="parameter-step">+</button>`;
    [this.decrease, this.bar, this.increase] = this.element.children;
    this.nameText = this.bar.querySelector('.parameter-name');
    this.valueText = this.bar.querySelector('.parameter-value');

    this.followFinger();
    this.followKeys();
    this.repeatWhileHeld(this.decrease, -1);
    this.repeatWhileHeld(this.increase, 1);
  }

  showTexts(name, decrease, increase) {
    this.nameText.textContent = name;
    this.bar.setAttribute('aria-label', name);
    this.decrease.setAttribute('aria-label', decrease);
    this.increase.setAttribute('aria-label', increase);
  }

  show(value, text) {
    this.value = value;
    this.valueText.textContent = text;
    this.bar.setAttribute('aria-valuenow', value);
    this.bar.setAttribute('aria-valuetext', text);

    // Values that can be negative fill the bar from zero, the others from the left end.
    const position = this.positionOf(value);
    const origin = this.positionOf(Math.max(0, this.minimum));
    const start = this.minimum < 0 ? origin : 0;
    this.bar.style.setProperty('--low', Math.min(start, position));
    this.bar.style.setProperty('--high', Math.max(start, position));
    this.bar.style.setProperty('--mark', position < start ? 0 : 1);
  }

  positionOf(value) {
    return (value - this.minimum) / (this.maximum - this.minimum);
  }

  request(value) {
    const rounded = Math.round(value / this.step) * this.step;
    const wanted = Math.min(this.maximum, Math.max(this.minimum, Number(rounded.toFixed(6))));
    if (wanted !== this.value) {
      this.change(this.name, wanted);
    }
  }

  followFinger() {
    let start = null;
    this.bar.addEventListener('pointerdown', event => {
      start = { x: event.clientX, value: this.value, isDragging: false };
    });
    this.bar.addEventListener('pointermove', event => {
      if (!start) {
        return;
      }
      const moved = event.clientX - start.x;
      if (!start.isDragging && Math.abs(moved) >= DRAG_START) {
        start.isDragging = true;
        this.bar.setPointerCapture(event.pointerId);
      }
      if (start.isDragging) {
        this.request(start.value + (moved / this.bar.clientWidth) * (this.maximum - this.minimum));
      }
    });
    for (const type of ['pointerup', 'pointercancel', 'pointerleave']) {
      this.bar.addEventListener(type, event => {
        if (type !== 'pointerleave' || !start?.isDragging) {
          start = null;
        }
      });
    }
  }

  followKeys() {
    this.bar.addEventListener('keydown', event => {
      const steps = { ArrowLeft: -1, ArrowDown: -1, ArrowRight: 1, ArrowUp: 1, PageDown: -10, PageUp: 10 }[event.key];
      if (steps) {
        this.request(this.value + steps * this.step);
      } else if (event.key === 'Home') {
        this.request(this.minimum);
      } else if (event.key === 'End') {
        this.request(this.maximum);
      } else {
        return;
      }
      event.preventDefault();
    });
  }

  repeatWhileHeld(button, direction) {
    let timer = 0;
    let hasRepeated = false;
    const takeStep = () => this.request(this.value + direction * this.step);
    const repeat = () => {
      hasRepeated = true;
      takeStep();
      timer = setTimeout(repeat, REPEAT_INTERVAL);
    };
    button.addEventListener('pointerdown', () => {
      hasRepeated = false;
      timer = setTimeout(repeat, REPEAT_DELAY);
    });
    for (const type of ['pointerup', 'pointercancel', 'pointerleave']) {
      button.addEventListener(type, () => clearTimeout(timer));
    }
    // A click also comes from the keyboard and from screen readers.
    button.addEventListener('click', () => {
      if (!hasRepeated) {
        takeStep();
      }
      hasRepeated = false;
    });
  }
}
