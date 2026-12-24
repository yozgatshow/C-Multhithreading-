import * as THREE from './lib/three.module.min.js';

/** Exposure of the camera, EV at ISO 100. A little brighter than on the desktop, because phones are used in brighter places. */
const EXPOSURE = 7.2;

/** One ceiling luminaire: luminous flux in lm, size in m and colour, a neutral white. */
const LUMINAIRE = { flux: 9000, width: 1.5, depth: 0.24, color: [1, 0.985, 0.96] };

/** Width of a shadow picture, pixels. There is one per lamp, and phones are short of memory. */
const SHADOW_SIZE = 1024;

/** In front of the hub, the payload and its screw, m. */
const MARKER_DEPTH = 0.036;

/** Luminance of a lit LED, cd/m². */
const LED_LUMINANCE = 900;

// LD1 green, LD2 blue, LD3 red, as on the board.
const LED_COLORS = [[0.1, 1, 0.2], [0.1, 0.3, 1], [1, 0.08, 0.05]];

// In the order of Finish.cs, with the values of Assets/Titan/Materials.
const FINISHES = [
  { name: 'BrushedAluminium', color: 0xc6c8ca, metalness: 1, smoothness: [0.55, 0.68], mask: 'BrushedMetal_Mask', normal: 'BrushedMetal_Normal', relief: 0.6, repeat: [4.167, 16.667], anisotropy: 0.5 },
  { name: 'AnodisedBlack', color: 0x17181a, metalness: 0.5, smoothness: 0.56, normal: 'PowderCoat_Normal', relief: 0.3, repeat: [10, 10] },
  { name: 'StainlessSteel', color: 0xa9a7a3, metalness: 1, smoothness: [0.66, 0.78], mask: 'BrushedMetal_Mask', normal: 'BrushedMetal_Normal', relief: 0.35, repeat: [4.167, 16.667], anisotropy: 0.3 },
  { name: 'BlackOxideSteel', color: 0x1c1c1e, metalness: 0.8, smoothness: 0.55 },
  { name: 'PowderCoatGraphite', color: 0x24262a, metalness: 0, smoothness: 0.42, normal: 'PowderCoat_Normal', relief: 0.8, repeat: [10, 10] },
  { name: 'PowderCoatGunmetal', color: 0x4a4f55, metalness: 0, smoothness: 0.42, normal: 'PowderCoat_Normal', relief: 0.8, repeat: [10, 10] },
  { name: 'PowderCoatWhite', color: 0xd5d7d8, metalness: 0, smoothness: 0.42, normal: 'PowderCoat_Normal', relief: 0.8, repeat: [10, 10] },
  { name: 'SafetyOrange', color: 0xe8590c, metalness: 0, smoothness: 0.5 },
  { name: 'BlackPolymer', color: 0x141416, metalness: 0, smoothness: 0.44 },
  { name: 'Rubber', color: 0x1b1c1d, metalness: 0, smoothness: 0.17, normal: 'PowderCoat_Normal', relief: 1, repeat: [20, 20] },
  { name: 'WhitePrint', color: 0xe8e8e8, metalness: 0, smoothness: 0.4 },
  { name: 'BlackPrint', color: 0x0c0c0d, metalness: 0, smoothness: 0.4 },
  { name: 'CircuitBoard', color: 0xdfe3e2, metalness: 0, smoothness: 0.6 },
  { name: 'GoldContact', color: 0xffdb91, metalness: 1, smoothness: 0.75 },
  { name: 'EpoxyFloor', color: 0x8c9194, metalness: 0, smoothness: [0.55, 0.8], base: 'EpoxyFloor_BaseColor', mask: 'EpoxyFloor_Mask', repeat: [0.4167, 0.4167] },
  { name: 'WallPaint', color: 0xb9bdc0, metalness: 0, smoothness: 0.2, normal: 'WallPaint_Normal', relief: 1, repeat: [2.5, 2.5] },
  { name: 'LightPanel', color: 0xffffff, metalness: 0, smoothness: 0.3, luminance: LUMINAIRE.flux / (Math.PI * LUMINAIRE.width * LUMINAIRE.depth), glow: LUMINAIRE.color },
  { name: 'Display', color: 0x061a20, metalness: 0, smoothness: 0.85, luminance: 60, glow: [0.03, 0.55, 0.8] },
  { name: 'Marker', color: 0x2aa5c9, metalness: 0, smoothness: 0.5, luminance: 40, glow: [0.03, 0.55, 0.8] },
  { name: 'IndicatorLight', color: 0x3a3a3a, metalness: 0, smoothness: 0.7 },
];

const middle = value => (Array.isArray(value) ? 0.5 * (value[0] + value[1]) : value);

/** The textures belong to the desktop version, which keeps smoothness in the alpha channel. three.js expects roughness in green. */
function useSmoothnessInAlpha(material, [least, most]) {
  material.onBeforeCompile = shader => {
    shader.fragmentShader = shader.fragmentShader.replace(
      '#include <roughnessmap_fragment>',
      `float roughnessFactor = 1.0 - mix(${least.toFixed(3)}, ${most.toFixed(3)}, texture2D(roughnessMap, vRoughnessMapUv).a);`);
  };
  material.customProgramCacheKey = () => material.name;
}

/**
 * Fits the lens to the canvas. What the camera looks at appears in the middle of the part that can be seen.
 * @param canvas Width and height, and how much of it lies under an app's bar (top) or the phone's own camera (left), px.
 * @returns Slope between the lines of sight of neighbouring pixels in the middle.
 */
export function fitLens(camera, { width, height, left, top }) {
  const visibleWidth = width - left;
  const visibleHeight = height - top;
  const slopePerPixel = (2 * Math.tan(0.5 * Laboratory.fieldOfView)) / Math.min(visibleWidth, visibleHeight);
  camera.fov = THREE.MathUtils.radToDeg(2 * Math.atan(0.5 * visibleHeight * slopePerPixel));
  camera.setViewOffset(visibleWidth, visibleHeight, -left, -top, width, height);
  return slopePerPixel;
}

/** The laboratory in 3D. It shows the state of the workbench and never changes it. */
export class Laboratory {
  /** Of the narrower side of the picture, rad. The same lens as in the desktop version. */
  static fieldOfView = THREE.MathUtils.degToRad(35);

  constructor(canvas, workbench) {
    this.workbench = workbench;
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
    this.renderer.toneMapping = THREE.NeutralToneMapping;
    this.renderer.toneMappingExposure = 1 / (1.2 * 2 ** EXPOSURE);
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFShadowMap;
    this.renderer.shadowMap.autoUpdate = false;

    this.materials = FINISHES.map(finish => this.createMaterial(finish));
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(35, 1, 0.03, 30);

    for (const name of ['Room', 'Furniture', 'TestStand', 'Board']) {
      this.scene.add(this.createModel(name));
    }
    this.leds = LED_COLORS.map((_, i) => this.createLed(i));
    this.addLamps();
    this.arm = new THREE.Group();
    this.arm.position.fromArray(workbench.GetModelPosition('TestStand'));
    this.scene.add(this.arm);
    this.parts = {};
    this.marker = this.createModel('CentreOfMass');
    this.scene.add(this.marker);
    this.surroundings = [];
    this.captureSurroundings();
    this.showDesign();

    // Phones may take the graphics memory away while another app is in front. three.js brings back everything but the pictures of the
    // surroundings. They are gone with the memory, so there is nothing to dispose of.
    canvas.addEventListener('webglcontextrestored', () => {
      this.surroundings = [];
      this.captureSurroundings();
    });
  }

  createMaterial({ name, color, metalness, smoothness, luminance, glow }) {
    const material = new THREE.MeshPhysicalMaterial({ name, color, metalness, roughness: 1 - middle(smoothness) });
    if (luminance) {
      material.emissive.fromArray(glow);
      material.emissiveIntensity = luminance;
    }
    return material;
  }

  /** Adds the surface structure. The laboratory is usable without it, so nobody has to wait for the pictures. */
  async addTextures() {
    const names = new Set(FINISHES.flatMap(({ base, mask, normal }) => [base, mask, normal]).filter(Boolean));
    const loader = new THREE.TextureLoader();
    const textures = new Map(await Promise.all([...names].map(async name => [name, await loader.loadAsync(`textures/${name}.png`)])));
    const get = (name, repeat, colorSpace = THREE.NoColorSpace) => {
      const texture = textures.get(name).clone();
      texture.colorSpace = colorSpace;
      texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
      texture.repeat.fromArray(repeat);
      texture.anisotropy = 4;
      return texture;
    };

    FINISHES.forEach((finish, i) => {
      const material = this.materials[i];
      if (finish.base) {
        material.map = get(finish.base, finish.repeat, THREE.SRGBColorSpace);
      }
      if (finish.normal) {
        material.normalMap = get(finish.normal, finish.repeat);
        material.normalScale.setScalar(finish.relief);
      }
      if (finish.mask) {
        material.roughnessMap = get(finish.mask, finish.repeat);
        useSmoothnessInAlpha(material, finish.smoothness);
      }
      material.anisotropy = finish.anisotropy ?? 0;
      material.needsUpdate = true;
    });
    this.captureSurroundings();
  }

  createModel(name) {
    const model = new THREE.Group();
    model.position.fromArray(this.workbench.GetModelPosition(name));
    const bytes = this.workbench.GetModel(name);
    const integers = new Uint32Array(bytes.buffer, bytes.byteOffset, bytes.byteLength / 4);
    const floats = new Float32Array(bytes.buffer, bytes.byteOffset, bytes.byteLength / 4);
    let at = 1;
    for (let part = 0; part < integers[0]; part++) {
      const [finish, vertexCount, indexCount] = integers.subarray(at, at + 3);
      at += 3;
      const vertices = new THREE.InterleavedBuffer(floats.subarray(at, at + 8 * vertexCount), 8);
      at += 8 * vertexCount;
      const geometry = new THREE.BufferGeometry();
      geometry.setAttribute('position', new THREE.InterleavedBufferAttribute(vertices, 3, 0));
      geometry.setAttribute('normal', new THREE.InterleavedBufferAttribute(vertices, 3, 3));
      geometry.setAttribute('uv', new THREE.InterleavedBufferAttribute(vertices, 2, 6));
      geometry.setIndex(new THREE.BufferAttribute(integers.subarray(at, at + indexCount), 1));
      at += indexCount;
      const mesh = new THREE.Mesh(geometry, this.materials[finish]);
      mesh.castShadow = FINISHES[finish].name !== 'LightPanel';
      mesh.receiveShadow = true;
      model.add(mesh);
    }
    return model;
  }

  createLed(index) {
    const led = this.createModel(`Led${index}`);
    const material = led.children[0].material.clone();
    led.children[0].material = material;
    this.scene.add(led);
    return material;
  }

  addLamps() {
    const positions = this.workbench.GetLuminaires();
    for (let i = 0; i < positions.length; i += 3) {
      // A luminaire is a flat plate: it shines straight down with flux / π candela and less towards the side, with the cosine of the
      // angle. The soft edge of the widest possible cone comes close to that.
      const lamp = new THREE.SpotLight(0xffffff, LUMINAIRE.flux / Math.PI, 0, 0.5 * Math.PI, 1, 2);
      lamp.color.fromArray(LUMINAIRE.color);
      lamp.position.set(positions[i], positions[i + 1] - 0.05, positions[i + 2]);
      lamp.target.position.set(positions[i], 0, positions[i + 2]);
      lamp.castShadow = true;
      lamp.shadow.focus = 0.7;
      lamp.shadow.mapSize.set(SHADOW_SIZE, SHADOW_SIZE);
      lamp.shadow.bias = -0.0005;
      lamp.shadow.normalBias = 0.015;
      lamp.shadow.radius = 3;
      this.scene.add(lamp, lamp.target);
    }
  }

  /**
   * Photographs the finished room in all directions from the place of the rig. The picture gives every surface the light that comes back
   * from walls and floor. Each new picture is taken in the light of the last one, so the light bounces once more. Metal gets a picture
   * that also shows the luminaires, because it has to mirror them; anywhere else they would count twice, as they are lamps already.
   */
  captureSurroundings() {
    const generator = new THREE.PMREMGenerator(this.renderer);
    const panels = this.materials.find(material => material.name === 'LightPanel');
    const metals = this.materials.filter(material => material.metalness === 1);
    const takePicture = () => {
      this.renderer.shadowMap.needsUpdate = true;
      return generator.fromScene(this.scene, 0, 0.05, 20);
    };

    this.scene.position.copy(this.arm.position).negate();
    this.scene.environment = null;
    this.surroundings.forEach(picture => picture.dispose());
    metals.forEach(material => { material.envMap = null; });
    this.arm.visible = false;
    const isMarkerVisible = this.marker.visible;
    this.marker.visible = false;
    panels.visible = false;
    let picture = null;
    for (let bounce = 0; bounce < 3; bounce++) {
      const previous = picture;
      picture = takePicture();
      this.scene.environment = picture.texture;
      previous?.dispose();
    }
    panels.visible = true;
    const mirrored = takePicture();
    metals.forEach(material => { material.envMap = mirrored.texture; });
    this.surroundings = [picture, mirrored];
    generator.dispose();

    this.arm.visible = true;
    this.marker.visible = isMarkerVisible;
    this.scene.position.set(0, 0, 0);
    this.renderer.shadowMap.needsUpdate = true;
    this.isDirty = true;
  }

  /** Takes over a changed design and rebuilds the parts whose shape follows it. */
  showDesign() {
    const length = this.workbench.GetParameter('ArmLength');
    const payload = this.workbench.GetParameter('PayloadMass');
    if (length !== this.shownLength) {
      this.shownLength = length;
      this.replacePart('Beam');
    }
    if (payload !== this.shownPayload) {
      this.shownPayload = payload;
      this.replacePart('Payload');
    }
    this.parts.Payload.position.x = length;
    this.centreOfMassDistance = this.workbench.GetCentreOfMassDistance();
    this.shownAngle = NaN;
  }

  replacePart(name) {
    const previous = this.parts[name];
    if (previous) {
      this.arm.remove(previous);
      previous.children.forEach(mesh => mesh.geometry.dispose());
    }
    this.parts[name] = this.createModel(name);
    this.arm.add(this.parts[name]);
  }

  set showsCentreOfMass(value) {
    this.marker.visible = value;
    this.isDirty = true;
  }

  /** @param canvas As for fitLens. */
  resize(canvas, pixelRatio) {
    this.renderer.setPixelRatio(pixelRatio);
    this.renderer.setSize(canvas.width, canvas.height, false);
    this.slopePerPixel = fitLens(this.camera, canvas);
    this.isDirty = true;
  }

  /** @param name One of the view names in UiText.cs. */
  showView(name) {
    this.workbench.ShowView(name, Laboratory.fieldOfView);
  }

  /** Moves the camera so that the point under the finger stays under it. */
  moveCamera(right, down) {
    const metresPerPixel = this.slopePerPixel * this.workbench.GetCameraDistance();
    this.workbench.PanCamera(-right * metresPerPixel, down * metresPerPixel);
  }

  /** Draws a picture if anything in it has changed, and tells whether it did. */
  update() {
    this.showArm(this.workbench.GetAngle());
    this.showLeds(this.workbench.GetLeds());
    this.showCamera(this.workbench.GetCamera());
    if (!this.isDirty) {
      return false;
    }
    this.isDirty = false;
    this.renderer.render(this.scene, this.camera);
    return true;
  }

  showArm(angle) {
    if (angle === this.shownAngle) {
      return;
    }
    this.shownAngle = angle;
    this.arm.rotation.z = angle;
    // The marker follows the arm but stays upright, because the weight always points down.
    this.marker.position.set(Math.cos(angle), Math.sin(angle), 0).multiplyScalar(this.centreOfMassDistance).add(this.arm.position);
    this.marker.position.z += MARKER_DEPTH;
    this.renderer.shadowMap.needsUpdate = true;
    this.isDirty = true;
  }

  showLeds(leds) {
    if (leds === this.shownLeds) {
      return;
    }
    this.shownLeds = leds;
    this.leds.forEach((material, i) => {
      material.emissive.fromArray(LED_COLORS[i]);
      material.emissiveIntensity = leds & (1 << i) ? LED_LUMINANCE : 0;
    });
    this.isDirty = true;
  }

  showCamera(pose) {
    if (this.shownPose?.every((value, i) => value === pose[i])) {
      return;
    }
    this.shownPose = pose;
    this.camera.position.fromArray(pose, 0);
    this.camera.up.fromArray(pose, 6);
    this.camera.lookAt(pose[0] + pose[3], pose[1] + pose[4], pose[2] + pose[5]);
    this.isDirty = true;
  }
}
