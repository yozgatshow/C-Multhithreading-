import { followGestures } from './gestures.js';
import { Laboratory } from './laboratory.js';
import { Panel } from './panel.js';
import { Resolution } from './resolution.js';

const DEGREES_PER_PIXEL = 0.3;

/** After a pause, for example behind another app, the experiment goes on where it was instead of catching up, s. */
const LONGEST_FRAME = 0.1;

async function start() {
  const app = document.querySelector('.app');
  const workbench = await loadWorkbench();
  const laboratory = new Laboratory(app.querySelector('.picture'), workbench);
  const panel = new Panel(app, workbench, laboratory);
  const resolution = new Resolution();

  const stage = app.querySelector('.stage');
  const fit = () => {
    const covered = getComputedStyle(stage);
    laboratory.resize({
      width: stage.clientWidth,
      height: stage.clientHeight,
      left: parseFloat(covered.paddingLeft),
      top: parseFloat(covered.paddingTop),
    }, resolution.pixelRatio);
  };
  new ResizeObserver(fit).observe(stage);
  fit();

  const explore = action => (...values) => {
    app.classList.add('is-explored');
    action(...values);
  };
  followGestures(app.querySelector('.picture'), {
    turn: explore((right, down) => workbench.OrbitCamera(right * DEGREES_PER_PIXEL, down * DEGREES_PER_PIXEL)),
    move: explore((right, down) => laboratory.moveCamera(right, down)),
    magnify: explore(factor => workbench.MagnifyCamera(factor)),
    goHome: () => laboratory.showView('ViewHome'),
  });

  let previous = performance.now();
  const frame = now => {
    const elapsed = Math.max(0, (now - previous) / 1000);
    previous = now;
    workbench.Advance(Math.min(elapsed, LONGEST_FRAME));
    panel.update(elapsed);
    const isDrawn = laboratory.update();
    if (resolution.follow(elapsed, isDrawn)) {
      fit();
    }
    requestAnimationFrame(frame);
  };
  frame(previous);

  app.inert = false;
  document.querySelector('#loading').hidden = true;
  await laboratory.addTextures();
}

/** The smallest module with a vector instruction. iOS understands them since 16.4. */
const VECTOR_MODULE = new Uint8Array([
  0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15, 253, 98, 11,
]);

/** Starts .NET and returns the methods of Workbench.cs. */
async function loadWorkbench() {
  // .NET needs vector instructions. Without them it would not fail but wait forever.
  if (typeof WebAssembly === 'undefined' || !WebAssembly.validate(VECTOR_MODULE)) {
    throw new Error('WebAssembly SIMD is not available.');
  }
  const progress = document.querySelector('#loading progress');
  const { dotnet } = await import('./dotnet/dotnet.js');
  const runtime = await dotnet
    .withModuleConfig({ onDownloadResourceProgress: (loaded, total) => { progress.value = loaded / total; } })
    .create();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  return exports.Titan.Web.Workbench;
}

start().catch(error => {
  console.error(error);
  document.querySelector('#loading').hidden = true;
  document.querySelector('#failure').hidden = false;
  document.querySelector('#failure pre').textContent = String(error);
});
