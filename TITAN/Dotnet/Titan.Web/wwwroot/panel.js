import { Chart } from './chart.js';
import { ParameterBar } from './parameter-bar.js';

/** Numbers that change faster cannot be read, s. */
const TEXT_INTERVAL = 0.1;

/** Time between two pictures of a chart, s. */
const CHART_INTERVAL = 0.03;

const STORAGE_KEY = 'titan.phone';

const CONDITIONS = {
  Ready: { text: 'ConditionReady', color: '--ready' },
  Moving: { text: 'ConditionMoving', color: '--moving' },
  HoldingTarget: { text: 'ConditionHolding', color: '--holding' },
  Overloaded: { text: 'ConditionOverloaded', color: '--overloaded' },
  Fault: { text: 'ConditionFault', color: '--fault' },
};

/**
 * Everything around the picture. Touches only call the workbench and the laboratory; whatever is shown is read back from them, so the
 * panel can never disagree with the simulation.
 */
export class Panel {
  constructor(app, workbench, laboratory) {
    this.app = app;
    this.workbench = workbench;
    this.laboratory = laboratory;
    this.untilTexts = 0;
    this.untilCharts = 0;
    this.drawnRecording = -1;

    this.addParameters();
    this.addReadings();
    this.addCharts();
    this.bindTabs();
    this.bindExperiments();
    this.bindTransport();
    this.bindViews();
    this.all('[data-language]').forEach(button => {
      button.addEventListener('click', () => {
        this.showLanguage(button.dataset.language);
        this.save();
      });
    });
    this.restore();
  }

  find(selector) {
    return this.app.querySelector(selector);
  }

  all(selector) {
    return [...this.app.querySelectorAll(selector)];
  }

  text(name, ...inserts) {
    return inserts.reduce((text, insert, i) => text.replace(`{${i}}`, insert), this.workbench.GetText(name, this.language));
  }

  /** @param elapsed Time since the last call, s. */
  update(elapsed) {
    this.untilTexts -= elapsed;
    if (this.untilTexts <= 0) {
      this.untilTexts = TEXT_INTERVAL;
      this.showState();
    }

    this.untilCharts -= elapsed;
    if (this.untilCharts <= 0 && !this.find('#charts').hidden) {
      const recording = this.workbench.GetRecordingVersion();
      if (recording !== this.drawnRecording) {
        this.untilCharts = CHART_INTERVAL;
        this.drawnRecording = recording;
        const samples = this.workbench.ReadSamples();
        this.charts.forEach(chart => chart.draw(samples));
      }
    }
  }

  /** Draws the charts again although the recording is the same, because their size or language changed. */
  refreshCharts() {
    this.drawnRecording = -1;
  }

  // ---------- Building ----------

  addParameters() {
    this.bars = new Map();
    for (const group of this.all('[data-parameters]')) {
      for (const name of group.dataset.parameters.split(' ')) {
        const bar = new ParameterBar(name, this.workbench.GetParameterRange(name), (...change) => this.changeParameter(...change));
        this.bars.set(name, bar);
        group.append(bar.element);
      }
    }
  }

  addReadings() {
    for (const group of this.all('[data-readings]')) {
      for (const name of group.dataset.readings.split(' ')) {
        group.insertAdjacentHTML('beforeend', `
          <div class="reading">
            <dt data-text="${name}"></dt>
            <dd class="value" data-reading="${name}"></dd><dd class="unit">${this.workbench.GetReadingUnit(name)}</dd>
          </div>`);
      }
    }
    // The three large numbers carry their unit with them.
    this.all('.figures [data-reading]').forEach(element => {
      const unit = this.workbench.GetReadingUnit(element.dataset.reading);
      element.innerHTML = `<span></span>${unit === '°' ? unit : ` <span class="unit">${unit}</span>`}`;
    });
    this.readings = this.all('[data-reading]').map(element => ({
      name: element.dataset.reading,
      element: element.firstElementChild ?? element,
    }));
  }

  addCharts() {
    this.charts = [
      new Chart(this.workbench, {
        color: 'var(--accent)', signal: 1, signalName: 'Angle', reference: 2, referenceName: 'Target', unit: '°', decimals: 2, smallestSpan: 10,
      }),
      new Chart(this.workbench, {
        color: 'var(--orange)', signal: 3, signalName: 'JointTorque', reference: 4, referenceName: 'PhoneNeeded', unit: ' N·m', decimals: 2, smallestSpan: 5,
      }),
    ];
    this.find('#charts').append(...this.charts.map(chart => chart.element));
    new ResizeObserver(() => this.refreshCharts()).observe(this.find('#charts'));
  }

  // ---------- Controls ----------

  bindTabs() {
    this.tabs = this.all('[role="tab"]');
    this.tabs.forEach((tab, i) => {
      tab.addEventListener('click', () => {
        this.app.classList.remove('is-closed');
        this.selectTab(tab);
        this.save();
      });
      tab.addEventListener('keydown', event => {
        const direction = { ArrowLeft: -1, ArrowRight: 1 }[event.key];
        if (direction) {
          const next = this.tabs[(i + direction + this.tabs.length) % this.tabs.length];
          next.focus();
          next.click();
        }
      });
    });
    this.find('.sheet-toggle').addEventListener('click', () => this.app.classList.toggle('is-closed'));
  }

  selectTab(selected) {
    for (const tab of this.tabs) {
      const isSelected = tab === selected;
      tab.setAttribute('aria-selected', isSelected);
      tab.tabIndex = isSelected ? 0 : -1;
      this.find(`#${tab.getAttribute('aria-controls')}`).hidden = !isSelected;
    }
    this.selectedTab = selected.id;
    this.untilTexts = 0;
    this.refreshCharts();
  }

  bindExperiments() {
    this.experiments = this.all('[data-preset]');
    for (const button of this.experiments) {
      // One touch is enough to see what happens.
      button.addEventListener('click', () => {
        this.workbench.LoadPreset(Number(button.dataset.preset));
        this.workbench.Play();
        this.showDesign();
        this.save();
      });
    }
  }

  bindTransport() {
    const run = action => () => {
      action();
      this.untilTexts = 0;
    };
    this.find('#play').addEventListener('click', run(() => {
      if (this.workbench.IsPlaying()) {
        this.workbench.Pause();
      } else {
        this.workbench.Play();
      }
    }));
    this.find('#step').addEventListener('click', run(() => this.workbench.Step()));
    this.find('#reset').addEventListener('click', run(() => this.workbench.Reset()));
    this.find('#speed').addEventListener('change', event => this.workbench.SetSpeed(Number(event.target.value)));
  }

  bindViews() {
    const button = this.find('#view-button');
    const menu = this.find('#view-menu');
    const open = isOpen => {
      menu.hidden = !isOpen;
      button.setAttribute('aria-expanded', isOpen);
    };
    button.addEventListener('click', () => open(menu.hidden));
    document.addEventListener('pointerdown', event => {
      if (!menu.contains(event.target) && !button.contains(event.target)) {
        open(false);
      }
    });
    document.addEventListener('keydown', event => {
      if (event.key === 'Escape') {
        open(false);
      }
    });
    for (const view of this.all('[data-view]')) {
      view.addEventListener('click', () => {
        this.laboratory.showView(view.dataset.view);
        open(false);
      });
    }
    const centre = this.find('#centre-of-mass');
    centre.addEventListener('click', () => {
      const isShown = centre.getAttribute('aria-pressed') !== 'true';
      centre.setAttribute('aria-pressed', isShown);
      this.laboratory.showsCentreOfMass = isShown;
    });
  }

  changeParameter(name, value) {
    this.workbench.SetParameter(name, value);
    this.showDesign();
    this.save();
  }

  // ---------- Showing ----------

  showLanguage(language) {
    this.language = language;
    document.documentElement.lang = language === 'Turkish' ? 'tr' : 'en';
    this.all('[data-text]').forEach(element => { element.textContent = this.text(element.dataset.text); });
    this.all('[data-label]').forEach(element => element.setAttribute('aria-label', this.text(element.dataset.label)));
    this.all('[data-language]').forEach(button => button.setAttribute('aria-pressed', button.dataset.language === language));
    this.experiments.forEach(button => {
      button.querySelector('span').textContent = this.describeTorques(this.workbench.GetPresetTorques(Number(button.dataset.preset)));
    });
    this.bars.forEach((bar, name) => {
      const label = this.text(name);
      bar.showTexts(label, this.text('PhoneDecrease', label), this.text('PhoneIncrease', label));
    });
    this.showDesign();
    this.refreshCharts();
  }

  describeTorques(torques) {
    return this.text('PhoneTorques', ...torques.map(torque => this.workbench.FormatNumber(torque, 2)));
  }

  /** Everything that only changes with the design. */
  showDesign() {
    this.bars.forEach((bar, name) => {
      const unit = this.workbench.GetParameterUnit(name);
      const space = /^[°:]/.test(unit) ? '' : ' ';
      bar.show(this.workbench.GetParameter(name), this.workbench.GetParameterText(name) + space + unit);
    });
    const preset = this.workbench.GetPreset();
    this.experiments.forEach(button => button.setAttribute('aria-pressed', Number(button.dataset.preset) === preset));

    const torques = this.workbench.GetTorques();
    const load = torques[0] / torques[1];
    this.find('.torques').classList.toggle('is-too-much', load > 1);
    this.find('.torques-text').textContent = this.describeTorques(torques);
    this.find('.meter-fill').style.width = `${100 * Math.min(1, load)}%`;

    this.laboratory.showDesign();
    this.untilTexts = 0;
    this.refreshCharts();
  }

  showState() {
    const isPlaying = this.workbench.IsPlaying();
    this.app.classList.toggle('is-playing', isPlaying);
    this.find('#play span').textContent = this.text(isPlaying ? 'Pause' : 'Play');
    this.find('#step').disabled = isPlaying;
    this.find('.slow').hidden = !this.workbench.IsFallingBehind();
    this.find('.time').textContent = `${this.workbench.FormatNumber(this.workbench.GetTime(), 2)} s`;

    const condition = CONDITIONS[this.workbench.GetCondition()];
    this.find('.status').style.setProperty('--condition', `var(${condition.color})`);
    // Screen readers announce every change of this text, so it is only set when it differs.
    const text = this.text(condition.text);
    if (this.find('.condition').textContent !== text) {
      this.find('.condition').textContent = text;
    }

    const areReadingsVisible = !this.find('#readings').hidden;
    for (const { name, element } of this.readings) {
      if (areReadingsVisible || element.closest('.figures')) {
        element.textContent = this.workbench.GetReading(name);
      }
    }
  }

  // ---------- Memory ----------

  /** Keeps language, tab and design for the next visit. Some browsers forbid it; then every visit starts afresh. */
  save() {
    const parameters = Object.fromEntries([...this.bars.keys()].map(name => [name, this.workbench.GetParameter(name)]));
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify({ language: this.language, tab: this.selectedTab, parameters }));
    } catch {
      // Nothing is lost but the convenience.
    }
  }

  restore() {
    let saved = {};
    try {
      saved = JSON.parse(localStorage.getItem(STORAGE_KEY)) ?? {};
    } catch {
      // As above, or somebody else wrote there.
    }
    for (const [name, value] of Object.entries(saved.parameters ?? {})) {
      if (this.bars.has(name) && Number.isFinite(value)) {
        this.workbench.SetParameter(name, value);
      }
    }
    this.selectTab(this.tabs.find(tab => tab.id === saved.tab) ?? this.tabs[0]);
    const isTurkish = navigator.language.toLowerCase().startsWith('tr');
    this.showLanguage(['Turkish', 'English'].includes(saved.language) ? saved.language : isTurkish ? 'Turkish' : 'English');
  }
}
