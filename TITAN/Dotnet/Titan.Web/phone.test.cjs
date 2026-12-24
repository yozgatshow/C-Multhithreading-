// Runs the published page like a phone would, with real touches. First "dotnet publish -c Release", then "node --test phone.test.cjs".
// Needs Node 20 and Playwright with Chromium.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const http = require('node:http');
const path = require('node:path');
const { after, before, describe, test } = require('node:test');
const { chromium } = require('playwright');

const ROOT = path.join(__dirname, 'bin/Release/net8.0/publish/wwwroot');
const TYPES = {
  '.css': 'text/css', '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json', '.png': 'image/png', '.wasm': 'application/wasm',
};

const PHONE = { width: 390, height: 664 };
const UNCOVERED = { top: 0, right: 0, bottom: 0, left: 0 };

let server;
let browser;
let address;

before(async () => {
  server = http.createServer((request, response) => {
    const file = path.join(ROOT, path.normalize(new URL(request.url, 'http://page').pathname).replace(/\/$/, '/index.html'));
    if (!fs.existsSync(file)) {
      response.writeHead(404).end();
      return;
    }
    response.writeHead(200, { 'content-type': TYPES[path.extname(file)] });
    fs.createReadStream(file).pipe(response);
  });
  await new Promise(resolve => { server.listen(0, '127.0.0.1', resolve); });
  address = `http://127.0.0.1:${server.address().port}/`;
  browser = await chromium.launch({ args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
});

after(async () => {
  await browser?.close();
  server?.close();
});

/**
 * Opens the page on a phone and gives it to the test. Any error in the page fails the test. Without a graphics card one picture takes about
 * a second, so nothing is drawn unless the test looks at it.
 * @param covered Edges of the screen that lie under an app's bar or the phone's camera, px.
 */
async function onPhone(run, { viewport = PHONE, covered = UNCOVERED, isDrawn = false } = {}) {
  const context = await browser.newContext({ viewport, deviceScaleFactor: 1, isMobile: true, hasTouch: true, locale: 'tr-TR' });
  const page = await context.newPage();
  await (await context.newCDPSession(page)).send('Emulation.setSafeAreaInsetsOverride', { insets: covered });
  if (!isDrawn) {
    await page.addInitScript(() => {
      WebGL2RenderingContext.prototype.drawElements = () => {};
      WebGL2RenderingContext.prototype.drawArrays = () => {};
    });
  }
  const problems = [];
  page.on('pageerror', error => problems.push(error.stack));
  page.on('console', message => {
    // Reading a picture back for a screenshot is slow, and the browser says so.
    if (['error', 'warning'].includes(message.type()) && !message.text().includes('ReadPixels')) {
      problems.push(message.text());
    }
  });
  page.on('request', request => {
    if (!request.url().startsWith(address) && !request.url().startsWith('blob:')) {
      problems.push(`The page asked ${request.url()}`);
    }
  });
  try {
    await open(page);
    await run(page);
    assert.deepEqual(problems, []);
  } finally {
    await context.close();
  }
}

async function open(page) {
  await page.goto(address);
  await page.locator('#loading').waitFor({ state: 'hidden' });
  assert.equal(await page.locator('#failure').isVisible(), false, await page.locator('#failure pre').textContent());
}

const tap = (page, selector) => page.locator(selector).tap();
const read = async (page, selector) => (await page.locator(selector).first().innerText()).replace(/\s+/g, ' ');
const readNumber = async (page, name) => parseFloat(await read(page, `.figures [data-reading="${name}"]`));

/** Moves fingers in a straight line. Each finger is [x, y, right, down], px. */
async function swipe(page, ...fingers) {
  const session = await page.context().newCDPSession(page);
  const touch = (type, part) => session.send('Input.dispatchTouchEvent', {
    type, touchPoints: type === 'touchEnd' ? [] : fingers.map(([x, y, right, down], id) => ({ id, x: x + part * right, y: y + part * down })),
  });
  await touch('touchStart', 0);
  for (let step = 1; step <= 10; step++) {
    await touch('touchMove', step / 10);
  }
  await touch('touchEnd', 1);
  // Browsers ignore a tap right after a swipe, because it could be meant to stop the scrolling. No finger is that fast anyway.
  await page.waitForTimeout(300);
}

async function middleOf(page, selector) {
  const { x, y, width, height } = await page.locator(selector).boundingBox();
  return [x + 0.5 * width, y + 0.5 * height];
}

// The same numbers as in PHYSICS_MODEL.md. The arm needs 12.2625 N·m when it is level and cos 45° of that at the end of the lift.
const experiments = [
  { preset: 0, name: 'the 20 N·m motor holds the arm', condition: 'Hedefte tutuyor', angle: 0, torque: 12.2625 },
  { preset: 1, name: 'the 10 N·m motor cannot hold it', condition: 'Motor bu yükü taşıyamıyor' },
  { preset: 2, name: 'the small motor holds it with a gearbox', condition: 'Hedefte tutuyor', angle: 0, torque: 12.2625 },
  { preset: 3, name: 'the 20 N·m motor lifts the load', condition: 'Hedefte tutuyor', angle: 45, torque: 12.2625 * Math.SQRT1_2 },
];

const obstacles = {
  'in Lockdown Mode': page => page.addInitScript(() => { delete window.WebAssembly; }),
  'before iOS 16.4': page => page.addInitScript(() => { WebAssembly.validate = () => false; }),
  'without 3D graphics': page => page.addInitScript(() => { HTMLCanvasElement.prototype.getContext = () => null; }),
  'when the connection breaks off': page => page.route('**/Titan.Simulation.wasm', route => route.abort()),
};

const screens = {
  'a small phone': [360, 560],
  'an iPhone SE': [375, 553],
  'an iPhone': [390, 664],
  'a large iPhone': [430, 739],
  'an iPhone SE on its side': [667, 331],
  'an iPhone on its side': [844, 340],
  'a large iPhone on its side': [932, 380],
  'an iPad': [820, 1100],
  // The Claude app draws the page under its own bar.
  'an iPhone in the Claude app': [390, 844, { top: 103, right: 0, bottom: 34, left: 0 }],
  'an iPhone in the Claude app, on its side': [844, 390, { top: 44, right: 59, bottom: 21, left: 59 }],
};

describe('phone', { concurrency: 4 }, () => {
  for (const { preset, name, condition, angle, torque } of experiments) {
    test(name, () => onPhone(async page => {
      await page.locator('#speed').selectOption('4');
      await tap(page, `[data-preset="${preset}"]`);
      await page.waitForFunction(() => parseFloat(document.querySelector('.time').textContent) > 6);
      await tap(page, '#play');
      await page.waitForFunction(() => document.querySelector('#play').innerText.trim() === 'Oynat');

      assert.equal(await read(page, '.condition'), condition);
      if (angle === undefined) {
        assert.ok(await readNumber(page, 'Angle') < -5, 'The arm has to sink.');
        assert.ok(await readNumber(page, 'JointTorque') <= 10, 'The motor cannot give more than it has.');
      } else {
        assert.ok(Math.abs(await readNumber(page, 'Angle') - angle) < 0.1);
        // The torque of a single millisecond trembles with the steps of the encoder.
        assert.ok(Math.abs(await readNumber(page, 'JointTorque') - torque) < 0.6);
      }
    }));
  }

  test('a finger sets a value sideways and scrolls the panel up and down', () => onPhone(async page => {
    await tap(page, '#tab-settings');
    const bar = '.parameter-bar[aria-label="Hedef açı"]';
    const value = async () => Number(await page.locator(bar).getAttribute('aria-valuenow'));
    const [x, y] = await middleOf(page, bar);

    await swipe(page, [x, y, 3, -60]);
    await page.waitForFunction(() => document.querySelector('#settings').scrollTop > 20);
    assert.equal(await value(), 45, 'Scrolling must not change a value.');

    await page.locator('#settings').evaluate(panel => { panel.scrollTop = 0; });
    await swipe(page, [x, y, -50, 0]);
    const dragged = await value();
    assert.ok(dragged < 20, `The value has to follow the finger, but is ${dragged}.`);
    await tap(page, '[aria-label="Hedef açı: artır"]');
    assert.ok(await value() > dragged);
  }));

  test('a heavier load shows at once that the motor is too weak', () => onPhone(async page => {
    await tap(page, '#tab-settings');
    assert.equal(await read(page, '.torques-text'), 'Yatayda gereken 12.26, eldeki 20 N·m');
    await page.locator('.parameter-bar[aria-label="Yük kütlesi"]').press('End');
    assert.equal(await page.locator('.torques.is-too-much').count(), 1);
    assert.equal(await page.locator('.experiment[aria-pressed="true"]').count(), 0, 'It is none of the prepared experiments any more.');
  }));

  test('gestures on the picture turn, enlarge and move by as much as the fingers do', () => onPhone(async page => {
    // Watches the movements themselves on an empty field, where every pixel counts.
    await page.evaluate(async () => {
      const { followGestures } = await import('./gestures.js');
      document.body.innerHTML = '<div id="field" style="position: fixed; inset: 0; touch-action: none"></div>';
      window.seen = { turn: [0, 0], move: [0, 0], magnify: 1, goHome: 0 };
      followGestures(document.querySelector('#field'), {
        turn: (right, down) => { seen.turn[0] += right; seen.turn[1] += down; },
        move: (right, down) => { seen.move[0] += right; seen.move[1] += down; },
        magnify: factor => { seen.magnify *= factor; },
        goHome: () => { seen.goHome++; },
      });
    });
    const seen = () => page.evaluate(() => {
      const { turn, move, magnify, goHome } = window.seen;
      window.seen = { turn: [0, 0], move: [0, 0], magnify: 1, goHome: 0 };
      return { turn: turn.map(Math.round), move: move.map(Math.round), magnify: Math.round(100 * magnify) / 100, goHome };
    });

    await swipe(page, [200, 300, 90, -40]);
    assert.deepEqual(await seen(), { turn: [90, -40], move: [0, 0], magnify: 1, goHome: 0 });
    await swipe(page, [150, 300, -50, 0], [250, 300, 50, 0]);
    assert.deepEqual(await seen(), { turn: [0, 0], move: [0, 0], magnify: 2, goHome: 0 });
    await swipe(page, [150, 300, 30, 60], [250, 300, 30, 60]);
    assert.deepEqual(await seen(), { turn: [0, 0], move: [30, 60], magnify: 1, goHome: 0 });
    await page.touchscreen.tap(200, 300);
    await page.touchscreen.tap(202, 301);
    assert.equal((await seen()).goHome, 1);
  }));

  test('a chart shows the numbers of the touched moment', () => onPhone(async page => {
    await tap(page, '[data-preset="3"]');
    await tap(page, '#tab-charts');
    await page.waitForFunction(() => parseFloat(document.querySelector('.time').textContent) > 2);
    await tap(page, '#play');
    const { x, y, width, height } = await page.locator('.chart canvas').first().boundingBox();
    await page.mouse.move(x + 0.15 * width, y + 0.5 * height);
    assert.match(await read(page, '.chart-time'), /^0\.\d\d s$/);
    assert.ok(parseFloat(await read(page, '.chart b')) < -45, 'The lift has only just begun.');
  }));

  test('design and language are still there on the next visit', () => onPhone(async page => {
    await tap(page, '[data-preset="1"]');
    await tap(page, '#view-button');
    await tap(page, '[data-language="English"]');
    await open(page);
    assert.equal(await page.locator('[data-preset="1"]').getAttribute('aria-pressed'), 'true');
    assert.equal(await read(page, '#play'), 'Play');
  }));

  for (const [name, obstruct] of Object.entries(obstacles)) {
    test(`the page says what it needs ${name}`, async () => {
      const context = await browser.newContext({ viewport: PHONE });
      try {
        const page = await context.newPage();
        await obstruct(page);
        await page.goto(address);
        await page.locator('#failure').waitFor();
        assert.match(await read(page, '#failure'), /iOS 16\.4 .* Kilitleme Modu .* Lockdown Mode/);
      } finally {
        await context.close();
      }
    });
  }

  test('the camera looks at the middle of what the phone leaves visible', () => onPhone(async page => {
    const seen = await page.evaluate(async () => {
      const { PerspectiveCamera, Vector3 } = await import('./lib/three.module.min.js');
      const { fitLens } = await import('./laboratory.js');
      const camera = new PerspectiveCamera();
      const slopePerPixel = fitLens(camera, { width: 440, height: 400, left: 40, top: 100 });
      const toPixels = (right, up) => {
        const { x, y } = new Vector3(right, up, -1).project(camera);
        return [220 * (1 + x), 200 * (1 - y)].map(Math.round);
      };
      const halfAngle = (17.5 / 180) * Math.PI;
      return { middle: toPixels(0, 0), top: toPixels(0, Math.tan(halfAngle)), nearby: toPixels(20 * slopePerPixel, 0) };
    });
    // 400 × 300 px are visible, and 35° fit into the narrower side.
    assert.deepEqual(seen, { middle: [240, 250], top: [240, 100], nearby: [260, 250] });
  }));

  for (const [name, [width, height, covered = UNCOVERED]] of Object.entries(screens)) {
    test(`no text is cut off on ${name}, in either language`, () => onPhone(async page => {
      for (const language of ['Turkish', 'English']) {
        await tap(page, '#view-button');
        await tap(page, `[data-language="${language}"]`);
        assert.deepEqual(await findCutTexts(page, covered), [], `${language} menu`);
        await tap(page, '#view-button');
        for (const tab of ['experiments', 'settings', 'charts', 'readings']) {
          await tap(page, `#tab-${tab}`);
          assert.deepEqual(await findCutTexts(page, covered), [], `${language} ${tab}`);
        }
      }
    }, { viewport: { width, height }, covered }));
  }
});

test('the picture comes back after the phone has taken the graphics memory away', () => onPhone(async page => {
  /** Waits until the camera stands still and the textures are there. */
  const takePicture = async () => {
    let previous = null;
    for (;;) {
      const picture = await page.locator('.picture').screenshot();
      if (previous?.equals(picture)) {
        return picture;
      }
      previous = picture;
      await page.waitForTimeout(400);
    }
  };
  // The hint in front of the picture leaves with the first touch.
  const [x, y] = await middleOf(page, '.picture');
  await swipe(page, [x, y, 60, 0]);
  const complete = await takePicture();
  await page.evaluate(() => {
    const loss = document.querySelector('.picture').getContext('webgl2').getExtension('WEBGL_lose_context');
    loss.loseContext();
    setTimeout(() => loss.restoreContext(), 100);
  });
  await page.waitForTimeout(500);
  assert.ok(complete.equals(await takePicture()));
}, { isDrawn: true }));

/** Texts that do not fit into their box or reach into a covered edge of the screen. */
function findCutTexts(page, covered) {
  return page.evaluate(({ top, right, bottom, left }) => {
    const texts = document.createTreeWalker(document.querySelector('.app'), NodeFilter.SHOW_TEXT);
    const cut = [];
    while (texts.nextNode()) {
      const text = texts.currentNode;
      const box = text.parentElement;
      if (text.data.trim() && box.checkVisibility() && box.tagName !== 'OPTION') {
        const range = document.createRange();
        range.selectNodeContents(text);
        const inside = range.getBoundingClientRect();
        const outside = box.getBoundingClientRect();
        const isCutSideways = inside.left < Math.max(left, outside.left) - 1 || inside.right > Math.min(innerWidth - right, outside.right) + 1;
        const isCovered = !box.closest('.panel, .menu') && (inside.top < top - 1 || inside.bottom > innerHeight - bottom + 1);
        if (isCutSideways || isCovered) {
          cut.push(text.data.trim());
        }
      }
    }
    return cut;
  }, covered);
}
