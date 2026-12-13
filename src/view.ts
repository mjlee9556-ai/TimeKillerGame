import * as T from "three";
const scene = new T.Scene(),
  camera = new T.OrthographicCamera(-20, 20, 12, -12, 0.1, 160);
const renderer = new T.WebGLRenderer({ antialias: true });
document.body.prepend(renderer.domElement);
scene.add(new T.HemisphereLight(0xfffaff, 0xb2b9dc, 1.85));
const sun = new T.DirectionalLight(0xffead3, 2.25);
sun.position.set(-9, 16, 6);
scene.add(sun);
const canvas = document.createElement("canvas");
canvas.width = canvas.height = 1024;
const c = canvas.getContext("2d")!;
c.fillStyle = "#475465";
c.fillRect(0, 0, 1024, 1024);
for (let i = 0; i < 35000; i++) {
  c.fillStyle = i % 2 ? "#13233738" : "#adbbc522";
  c.fillRect(Math.random() * 1024, Math.random() * 1024, Math.random() * 5, 2);
}
for (let x of [72, 930, 505, 519]) {
  c.fillStyle = x === 72 || x === 930 ? "#dae1d37a" : "#edb748bf";
  for (let y = 0; y < 1024; y += 128)
    c.fillRect(x, y, 5, x > 100 && x < 900 ? 82 : 128);
}
for (let i = 0; i < 11; i++) c.fillRect(110 + i * 75, 56, 41, 102);
for (let i = 0; i < 900; i++) {
  c.fillStyle = "#37485a77";
  c.fillRect(Math.random() * 1024, Math.random() * 1024, 9, 4);
}
const tex = new T.CanvasTexture(canvas);
tex.colorSpace = T.SRGBColorSpace;
tex.wrapS = tex.wrapT = T.RepeatWrapping;
tex.repeat.set(8, 8);
const floor = new T.Mesh(
  new T.PlaneGeometry(256, 256),
  new T.MeshBasicMaterial({ map: tex }),
);
floor.rotation.x = -Math.PI / 2;
scene.add(floor);
const geometries = [
  new T.BoxGeometry(),
  new T.SphereGeometry(0.5, 9, 7),
  new T.OctahedronGeometry(0.5),
  new T.RingGeometry(0.975, 1, 64).rotateX(-Math.PI / 2),
  new T.CircleGeometry(0.5, 12).rotateX(-Math.PI / 2),
  new T.BoxGeometry(),
];
const batches = geometries.map((geo, i) => {
  const m = new T.InstancedMesh(
    geo,
    i < 2
      ? new T.MeshStandardMaterial({ flatShading: true })
      : new T.MeshBasicMaterial({
          transparent: i === 4,
          opacity: 0.48,
          side: T.DoubleSide,
        }),
    [9000, 5200, 3500, 1800, 650, 3000][i],
  );
  m.frustumCulled = false;
  scene.add(m);
  return m;
});
const obj = new T.Object3D(),
  color = new T.Color();
function part(i, x, y, z, w, h, d, tint, turn = 0, tilt = 0, roll = 0) {
  const mesh = batches[i];
  if (mesh.count >= mesh.instanceMatrix.count) return;
  obj.position.set(x, y, z);
  obj.scale.set(w, h, d);
  obj.rotation.set(tilt, turn, roll, "YXZ");
  obj.updateMatrix();
  mesh.setMatrixAt(mesh.count, obj.matrix);
  mesh.setColorAt(mesh.count++, color.set(tint));
}
function ring(x, z, r, col) {
  part(3, x, 0.055, z, r, 1, r, col);
}
function unit(x, z, a, scale, shirt, walk, hero = false, boss = false) {
  const sin = Math.sin(a),
    cos = Math.cos(a);
  function draw(i, u, y, v, w, h, d, col, tilt = 0) {
    part(
      i,
      x + (cos * u + sin * v) * scale,
      y * scale,
      z + (cos * v - sin * u) * scale,
      w * scale,
      h * scale,
      d * scale,
      col,
      a,
      tilt,
    );
  }
  const dark = 0x202636,
    skin = hero ? 0xffb987 : boss ? 0xaa5257 : 0x95ab92;
  draw(4, 0, 0.025, 0, 1.18, 1, 0.84, 0x08101c);
  for (let s of [-1, 1]) {
    draw(
      0,
      s * 0.17,
      0.33,
      s * walk * 0.15,
      0.235,
      0.65,
      0.27,
      dark,
      s * walk * 0.54,
    );
    draw(0, s * 0.384, 1.05, 0.28, 0.19, 0.19, 0.77, shirt, hero ? 0 : 0.23);
    draw(1, s * 0.384, hero ? 1 : 0.94, 0.68, 0.22, 0.25, 0.25, skin);
  }
  draw(0, 0, 0.89, 0, 0.63, 0.72, 0.43, shirt);
  draw(0, 0, 0.68, 0, 0.65, 0.1, 0.46, dark);
  draw(1, 0, 1.48, 0.1, 0.67, 0.69, 0.62, skin);
  draw(1, 0, 1.69, 0.045, 0.67, 0.38, 0.65, hero ? dark : 0x46484a);
  if (hero) {
    draw(1, 0, 1.68, -0.33, 0.35, 0.38, 0.4, dark);
    draw(0, 0, 1, -0.31, 0.49, 0.55, 0.23, dark);
    draw(5, 0, 1, -0.44, 0.32, 0.09, 0.04, 0x64fff9);
    draw(0, 0.18, 1.12, 0.85, 0.2, 0.22, 1.3, dark);
    draw(5, 0.18, 1.24, 0.85, 0.1, 0.04, 0.5, 0x78fff4);
  } else {
    draw(5, 0, 1.49, 0.4, 0.39, 0.065, 0.05, 0xff4923);
    if (boss) draw(0, 0, 1.16, 0, 1.09, 0.4, 0.75, shirt);
  }
}
function scenery(p) {
  for (let o of p.props) {
    const { x, z } = o;
    part(4, x, 0.015, z, 3.5, 1, 3, 0x0b1923);
    if (o.kind === 0) {
      part(0, x, 0.64, z, 2.3, 1.25, 4.5, 0xe9dfc6);
      part(0, x, 1.52, z - 0.4, 2.15, 0.7, 3.4, 0x1c3346);
      part(0, x, 1.95, z - 0.4, 2.25, 0.19, 3.6, 0xece7d6);
      part(0, x, 0.87, z, 2.34, 0.32, 4.55, 0xbe3b26);
      part(5, x, 2.13, z + 0.97, 1.45, 0.18, 0.3, 0xff4f32);
      for (let s of [-1, 1])
        for (let k of [-1, 1])
          part(0, x + s, 0.34, z + k * 1.45, 0.48, 0.7, 0.85, 0x182431);
    } else {
      part(0, x, 0.61, z, 1.25, 1.2, 1.25, o.kind === 1 ? 0xe46225 : 0x57766b);
      for (let k of [-0.4, 0.4])
        part(0, x + k, 0.63, z, 0.11, 1.27, 1.29, 0x263447);
      part(5, x, 1.23, z, 0.44, 0.04, 0.19, 0xffdb71);
    }
  }
}
function creature(e, angle, time) {
  const sin = Math.sin(angle),
    cos = Math.cos(angle);
  function draw(i, u, y, v, w, h, d, col, roll = 0) {
    part(
      i,
      e.x + cos * u + sin * v,
      y,
      e.z + cos * v - sin * u,
      w,
      h,
      d,
      col,
      angle,
      0,
      roll,
    );
  }
  const phase = time * 4 + e.id;
  const sides = [-1, 1];
  draw(4, 0, 0.02, 0, 1.34, 1, 1.05, 0x071220);
  if (e.type === "centipede") {
    for (let j = 0; j < 6; j++) {
      const x = Math.sin(phase * 2 - j) * 0.2;
      const z = -0.36 * j;
      draw(1, x, 0.32, z, 0.67 - j * 0.04, 0.48, 0.58, j ? 0x873831 : 0xeb6930);
      for (const s of sides)
        draw(
          0,
          x + s * 0.38,
          0.19,
          z + Math.sin(phase + j) * 0.11,
          0.44,
          0.09,
          0.09,
          0x341d29,
          -s * 0.48,
        );
    }
    draw(5, 0, 0.42, 0.24, 0.37, 0.1, 0.1, 0xffdf65);
  } else if (e.type === "turtle") {
    const bob = 0.035 * Math.sin(phase * 2);
    draw(1, 0, 0.44 + bob, 0, 1.87, 0.49, 2, 0xd8ac59);
    draw(1, 0, 0.63 + bob, -0.04, 1.77, 1.01, 1.94, 0x174845);
    draw(1, 0, 1.03 + bob, -0.04, 0.84, 0.33, 1.02, 0x47a777);
    draw(1, 0, 0.45 + bob, 1, 0.73, 0.6, 0.76, 0x81b752);
    for (const s of sides) {
      draw(5, s * 0.23, 0.55 + bob, 1.28, 0.14, 0.1, 0.14, 0xff4823);
      for (const k of sides) {
        const step = s * k * Math.sin(phase);
        draw(
          1,
          s * 0.71,
          0.2 + Math.max(0, step) * 0.12,
          k * 0.59 + step * 0.16,
          0.41,
          0.42,
          0.56,
          0x49723d,
        );
        draw(
          1,
          s * 0.48,
          0.88 + bob,
          k * 0.38,
          0.61,
          0.28,
          0.75,
          0x2b8867,
          -s * 0.54,
        );
      }
    }
  } else if (e.type === "frog") {
    const y = 0.43 + 0.7 * Math.max(0, Math.sin(phase));
    draw(1, 0, y, 0, 1.37, 0.89, 1.37, 0x659b34);
    draw(1, 0, y, 0.49, 1.04, 0.54, 0.78, 0xc0db54);
    draw(0, 0, y, 0.86, 0.64, 0.07, 0.05, 0x2b3122);
    for (const s of sides) {
      draw(1, s * 0.45, y + 0.4, 0.37, 0.39, 0.42, 0.44, 0x8abc3f);
      draw(1, s * 0.45, y + 0.48, 0.54, 0.2, 0.2, 0.2, 0x10181a);
      draw(1, s * 0.61, y - 0.14, -0.26, 0.49, 0.5, 1.06, 0x467631);
      draw(0, s * 0.54, y - 0.34, 0.5, 0.36, 0.12, 0.62, 0x93be42);
    }
  } else if (e.type === "beast") {
    draw(1, 0, 0.84, -0.2, 1.38, 1.15, 1.68, 0x923452);
    draw(1, 0, 0.8, 0.65, 0.94, 0.78, 0.97, 0x462638);
    for (const s of sides) {
      draw(2, s * 0.41, 1.23, 0.5, 0.33, 0.9, 0.33, 0xeeb58a, -s * 0.45);
      draw(5, s * 0.22, 0.99, 1, 0.15, 0.1, 0.12, 0xffbb32);
      for (const k of sides)
        draw(
          0,
          s * 0.53,
          0.41,
          k * 0.5 + s * k * 0.21 * Math.sin(phase * 2),
          0.33,
          0.79,
          0.38,
          0x4b2834,
        );
    }
  } else {
    const stone = e.type === "gargoyle";
    const y = (stone ? 1.28 : 1.9) + 0.21 * Math.sin(phase);
    const flap = Math.sin(phase * (stone ? 1.4 : 3)) * 0.78;
    const body = stone ? 0x69538a : 0x163852;
    draw(1, 0, y, 0, stone ? 0.95 : 0.54, stone ? 1.38 : 0.55, 1.1, body);
    draw(1, 0, y + (stone ? 0.57 : 0.15), 0.45, 0.58, 0.54, 0.56, body);
    if (!stone) draw(2, 0, y + 0.08, 0.84, 0.29, 0.28, 0.49, 0xffba39);
    for (const s of sides) {
      const size = stone ? 1.2 : 0.94;
      draw(
        0,
        s * (0.26 + size * 0.46 * Math.cos(flap)),
        y + size * 0.46 * Math.sin(flap),
        0,
        size,
        0.13,
        0.68,
        body,
        s * flap,
      );
      draw(
        2,
        s * (0.24 + size * Math.cos(flap)),
        y + size * Math.sin(flap),
        -0.17,
        0.86,
        0.17,
        0.8,
        stone ? 0xb091e2 : 0x4bacc2,
        s * flap,
      );
      draw(
        5,
        s * 0.13,
        y + (stone ? 0.64 : 0.21),
        0.71,
        0.1,
        0.09,
        0.08,
        0xff5242,
      );
      if (stone) {
        draw(2, s * 0.25, y + 0.92, 0.4, 0.2, 0.67, 0.23, 0xd8b5ea, -s * 0.36);
        draw(0, s * 0.36, y - 0.59, 0.1, 0.25, 0.69, 0.34, 0x3b3256, s * 0.25);
      }
    }
  }
}
const overlay = document.createElement("canvas");
overlay.style.pointerEvents = "none";
renderer.domElement.after(overlay);
const ink = overlay.getContext("2d")!;
// Silhouettes remain distinguishable when several effects share a target.
const iceMark = new Path2D("M0 -6V6 M-5 -3L5 3 M-5 3L5 -3");
const burnMark = new Path2D("M0 6Q-7 4 -4 -3L-2 0Q1 -3 0 -7Q9 2 0 6Z");
const curseMark = new Path2D("M0 -6L4 0L0 6L-4 0Z");
const shockMark = new Path2D("M1 -6L-5 1H-1L-2 6L5 -1H1L3 -6Z");
function drawSkills(p, w, h, radius) {
  if (overlay.width !== w || overlay.height !== h) {
    overlay.width = w;
    overlay.height = h;
  }
  ink.clearRect(0, 0, w, h);
  const unit = w / (camera.right - camera.left);
  const depth = (unit * 48) / Math.hypot(48, 32);
  const point = (x, z) => [w / 2 + (x - p.x) * unit, h / 2 + (z - p.z) * depth];
  function ellipse(x, y, r, stroke, fill) {
    ink.beginPath();
    ink.ellipse(x, y, r * unit, r * depth, 0, 0, Math.PI * 2);
    ink.strokeStyle = stroke;
    ink.fillStyle = fill;
    ink.fill();
    ink.stroke();
  }
  if (radius) ellipse(w / 2, h / 2, radius, "#69ffdaaa", "#56ffcd09");
  ink.save();
  ink.lineWidth = 1.8;
  ink.lineCap = "round";
  // Preserve the ground rings for the whole crowd. Reserve full badges for
  // elites and nearby threats when the screen cannot fit every status.
  const crowded = p.foes.length > 60;
  const badges = [];
  const threats = crowded
    ? p.foes.filter(e => e.kind || e.d <= 6)
        .sort((a, b) => b.kind - a.kind || a.d - b.d)
    : p.foes;
  for (const e of threats) {
    const ice = e.freeze > 0, burn = e.burn > p.anim, curse = e.curse > p.anim;
    const count = +ice + +burn + +curse + Number(!!e.shocked);
    if (!count) continue;
    const [cx, cy] = point(e.x, e.z);
    const top = cy - unit * (e.kind ? 2.8 : 1.55) - 7;
    if (cx < -40 || cx > w + 40 || top < -10 || top > h + 10) continue;
    if (crowded) {
      const half = count * 8 + 2;
      if (!e.kind && (badges.length >= 12 || top < 116 || top > h - 90 ||
          (Math.abs(cx - w / 2) < half + 25 && Math.abs(top - h / 2 + 18) < 38) ||
          badges.some(b => Math.abs(cx - b.x) < half + b.half && Math.abs(top - b.y) < 24))) continue;
      badges.push({x: cx, y: top, half});
    }
    ink.save();
    ink.translate(cx - 8 * (count - 1), top);
    ink.beginPath();
    ink.roundRect(-9, -9, count * 16 + 2, 18, 8);
    ink.fillStyle = "#071321dc";
    ink.fill();
    if (ice) {
      ink.strokeStyle = "#77edff";
      ink.stroke(iceMark);
      ink.translate(16, 0);
    }
    if (burn) {
      ink.fillStyle = "#ff8935";
      ink.fill(burnMark);
      ink.translate(16, 0);
    }
    if (curse) {
      ink.strokeStyle = "#ee89ff";
      ink.stroke(curseMark);
      ink.translate(16, 0);
    }
    if (e.shocked) {
      ink.fillStyle = "#fff057";
      ink.fill(shockMark);
    }
    ink.restore();
  }
  ink.restore();
  function vortex(x, y, r, phase) {
    ink.save();
    ink.lineCap = "round";
    for (let i = 0; i < 6; i++) {
      const size = r * (0.23 + i * 0.135);
      const a = phase * 10 + i * 0.86;
      ink.beginPath();
      ink.ellipse(x + Math.sin(a) * unit * 0.12, y - i * r * unit * 0.18,
        size * unit, size * depth * 0.36, -0.15, a, a + 4.9);
      ink.strokeStyle = i % 2 ? "#91ffec" : "#d8ffff";
      ink.lineWidth = 1.5 + i * 0.32;
      ink.stroke();
    }
    ink.restore();
  }
  if (p.stats[146]) {
    const [x, y] = point(p.x + 6 * Math.sin(p.anim * 2), p.z);
    vortex(x, y, 2, p.anim);
  }
  if (p.stats[78] && !(p.shieldWait > 0)) {
    const x = w / 2,
      y = h / 2 - unit * 0.53,
      r = unit * (1.23 + 0.04 * Math.sin(p.anim * 4));
    ink.save();
    const light = ink.createRadialGradient(x, y, r * 0.4, x, y, r);
    light.addColorStop(0, "#44deff08");
    light.addColorStop(1, "#54ddff60");
    ink.beginPath();
    ink.arc(x, y, r, 0, 2 * Math.PI);
    ink.fillStyle = light;
    ink.fill();
    ink.lineWidth = 2;
    ink.strokeStyle = "#8dedff";
    ink.stroke();
    ink.beginPath();
    ink.arc(x, y, r * 0.88, 3.6, 4.65);
    ink.strokeStyle = "white";
    ink.stroke();
    ink.restore();
  }
  function arc(x, y, u, v, seed) {
    ink.beginPath();
    ink.moveTo(x, y);
    const len = Math.hypot(u - x, v - y) || 1;
    for (let k = 1; k <= 10; k++) {
      const offset =
        k === 10
          ? 0
          : Math.sin(seed + k * 18.12 + p.anim * 42) * Math.min(14, len * 0.14);
      ink.lineTo(
        x + ((u - x) * k) / 10 + ((v - y) * offset) / len,
        y + ((v - y) * k) / 10 - ((u - x) * offset) / len,
      );
    }
    for (const [width, tint] of [
      [10, "#328aff50"],
      [5, "#60ccff"],
      [2, "white"],
    ]) {
      ink.lineWidth = width as number;
      ink.strokeStyle = tint as string;
      ink.stroke();
    }
    ink.lineWidth = 1;
  }
  function meteor(x, y, age) {
    const fall = Math.min(1, age / 0.42);
    const hit = Math.max(0, (age - 0.42) / 0.58);
    const size = Math.max(14, unit * 0.64);
    ink.save();
    ink.lineWidth = 2;
    ellipse(x, y, 0.85 + hit * 0.55, "#ffb54e", "#ff521737");
    ink.translate(x, y);
    ink.globalCompositeOperation = "lighter";
    if (fall < 1) {
      // Keep the flame trail on the inward side of the viewport.
      ink.rotate(x > w / 2 ? -0.48 : 0.48);
      ink.translate(0, -Math.min(8 * unit, h * 0.35) * (1 - fall * fall));
      const tail = ink.createLinearGradient(0, 0, 0, -6 * size);
      tail.addColorStop(0, "#fff8a8");
      tail.addColorStop(0.28, "#ff7112ec");
      tail.addColorStop(1, "#f3310000");
      ink.fillStyle = tail;
      for (let i = -1; i <= 1; i++) {
        ink.beginPath();
        ink.moveTo(-size, 0);
        ink.lineTo(i * size * 0.8, -size * (6 - Math.abs(i) * 2));
        ink.lineTo(size, 0);
        ink.fill();
      }
    } else {
      ink.lineCap = "round";
      for (let i = 0; i < 15; i++) {
        const a = i * 2.4;
        const reach = size * (1 + Math.sqrt(hit) * (1.4 + i % 3));
        const dx = Math.cos(a) * reach, dy = Math.sin(a) * reach * 0.8;
        ink.strokeStyle = i % 2 ? "#ff7624" : "#ffcd67";
        ink.beginPath();
        ink.moveTo(dx * 0.65, dy * 0.65);
        ink.lineTo(dx, dy);
        ink.stroke();
      }
    }
    const r = size * (fall < 1 ? 1.6 : 2.6 * (1 - hit));
    const glow = ink.createRadialGradient(0, 0, 0, 0, 0, r);
    glow.addColorStop(0, "#fffde0");
    glow.addColorStop(0.28, "#ffde62");
    glow.addColorStop(0.55, "#ff5308ed");
    glow.addColorStop(1, "#ff310000");
    ink.fillStyle = glow;
    ink.fillRect(-r, -r, 2 * r, 2 * r);
    ink.restore();
  }
  const labels = new Map<number, number>();
  const arcs = new Set<number>();
  for (const f of p.fx) {
    if (!f.kind && !f.cue) continue;
    const [x, y] = point(f.x, f.z);
    const age = Math.max(0, 1 - f.time / f.life);
    ink.globalAlpha = Math.min(1, 2 * (1 - age));
    if (!f.kind) {
      if (f.cue === "gust") vortex(x, y, f.r * Math.sqrt(age), p.anim);
      if (f.cue === "wind") ellipse(x, y, f.r, "#8dffe7", "#67ffdd28");
      if (f.cue === "heat" || f.cue === "ice") {
        ink.save();
        const hot = f.cue === "heat";
        ink.fillStyle = hot ? "#ff8c3c" : "#adf6ff";
        for (let i = 0; i < 14; i++) {
          const a = i * Math.PI / 7;
          const r = f.r * Math.sqrt(age);
          ink.save();
          ink.translate(x + r * unit * Math.cos(a), y + r * depth * Math.sin(a));
          if (!hot) ink.rotate(a + Math.PI / 2);
          ink.fill(hot ? burnMark : curseMark);
          ink.restore();
        }
        ink.restore();
      }
      if (f.cue === "execute") {
        ink.save();
        ink.strokeStyle = "#ff577d";
        ink.lineWidth = 4;
        ink.beginPath();
        for (const sign of [-1, 1]) {
          ink.moveTo(x - 14, y - 14 + 16 * sign);
          ink.lineTo(x + 14, y - 14 - 16 * sign);
        }
        ink.stroke();
        ink.restore();
      }
      continue;
    }
    if (f.kind === "smitePulse") {
      ellipse(x, y, f.r, "#fff4a4", "#ffd34128");
      ellipse(x, y, f.r * Math.sqrt(age), "#fffacd", "#ffdd6612");
      continue;
    }
    if (f.kind === "pulse") {
      ellipse(x, y, f.r, "#acffef", "#5dffcf19");
      continue;
    }
    const fire = f.kind === "meteor";
    if (fire) {
      meteor(x, y, age);
      if (age < 0.42) continue;
    }
    const bolt = f.kind === "bolt";
    const cell = Math.floor(x / 36) + 1000 * Math.floor(y / 30);
    if (bolt && crowded) {
      if (arcs.has(cell)) continue;
      arcs.add(cell);
    }
    const tint = f.kind === "curse" ? "#ed84ff" : f.kind === "frost" ? "#82eeff" :
      f.kind === "smite" ? "#ffdf65" : bolt ? "#beeeff" : "#8affd3";
    if (bolt) {
      if (f.u !== undefined) {
        const [u, v] = point(f.u, f.v);
        arc(u, v - 12, x, y - 12, f.x);
      }
      if (age < 0.75) {
        arc(x + 35, y - 220, x, y - 6, f.z);
        arc(x + 35, y - 110, x - 25, y - 50, f.x);
      }
    }
    if (!fire) ellipse(
      x,
      y,
      0.25 + age * 0.67,
      tint,
      tint + "4d",
    );
    ink.font = "bold 15px system-ui";
    ink.textAlign = "center";
    ink.lineWidth = 3;
    ink.strokeStyle = "#0a1628";
    ink.fillStyle =
      fire ? "#ffb641" : tint;
    const amount = String(Math.round(f.amount * 10) / 10);
    const row = labels.get(cell) ?? 0;
    if (crowded && !fire && (row >= 2 || labels.size >= 30)) continue;
    labels.set(cell, row + 1);
    const top = y - 28 - age * 32 - 20 * row;
    ink.strokeText(amount, x, top);
    ink.fillText(amount, x, top);
    ink.lineWidth = 1;
  }
  ink.globalAlpha = 1;
  if (crowded) {
    // Mark the player even when enemies stand on the same world position.
    ink.save();
    ink.lineWidth = 3;
    ellipse(w / 2, h / 2, 1.05, "#071321de", "transparent");
    ink.lineWidth = 1.6;
    ellipse(w / 2, h / 2, 1.05, "#fff8bd", "transparent");
    ink.translate(w / 2, h / 2 - unit * 1.7);
    ink.beginPath();
    ink.moveTo(-8, -8);
    ink.lineTo(0, 0);
    ink.lineTo(8, -8);
    ink.lineWidth = 6;
    ink.strokeStyle = "#09131e";
    ink.stroke();
    ink.lineWidth = 3;
    ink.strokeStyle = "#ffe478";
    ink.stroke();
    ink.restore();
  }
  if (p.strike) {
    const h = p.strike,
      [x, y] = point(h.x, h.z);
    ink.save();
    ink.lineWidth = 3;
    ellipse(x, y, h.r, "#ff4939", "#fc231331");
    ellipse(
      x,
      y,
      h.r * Math.max(0, 1 - h.time / h.life),
      "#ffb07e",
      "#ff292946",
    );
    ink.textAlign = "center";
    ink.font = "bold 16px system-ui";
    ink.strokeStyle = "#610708";
    ink.fillStyle = "#fff6e2";
    ink.strokeText("위험", x, y - h.r * depth - 7);
    ink.fillText("위험", x, y - h.r * depth - 7);
    ink.restore();
  }
}
let zoom = 1.5;
export function render(p, menu, dt, goal, radius = 0) {
  const w = innerWidth,
    h = innerHeight;
  if (renderer.domElement.width !== w || renderer.domElement.height !== h)
    renderer.setSize(w, h);
  zoom = menu ? 1.5 : zoom + (goal - zoom) * (1 - Math.exp(-dt / 0.55));
  const half = menu ? 6 : (Math.max(12, (17 * h) / w) * zoom) / 1.5;
  const cx = p.x - (menu ? ((half * w) / h) * 0.32 : 0);
  camera.left = (-half * w) / h;
  camera.right = -camera.left;
  camera.top = half;
  camera.bottom = -half;
  camera.position.set(cx, 48, p.z + (menu ? 47 : 32));
  camera.lookAt(cx, 0, p.z);
  camera.updateProjectionMatrix();
  floor.position.set(Math.round(cx / 32) * 32, 0, Math.round(p.z / 32) * 32);
  floor.material.color.set(
    [0xffffff, 0xe0ffdc, 0xe4ddff, 0xffdfba][p.stage % 4],
  );
  batches.forEach((m) => (m.count = 0));
  scenery(p);
  const t = p.anim;
  for (const e of p.foes) {
    if (Math.abs(e.x - cx) > camera.right + 4 ||
        Math.abs(e.z - p.z) > half * 1.21 + 6) continue;
    const boss = e.kind > 0;
    if (e.type && e.type !== "human")
      creature(e, Math.atan2(p.x - e.x, p.z - e.z), menu ? t : (e.motion ?? 0));
    else
      unit(
        e.x,
        e.z,
        Math.atan2(p.x - e.x, p.z - e.z),
        boss ? 1.5 + e.kind * 0.36 : 0.93,
        boss
          ? 0xad3444
          : [0x686c79, 0x7a4943, 0x31766c, 0x58658b, 0x997048][e.id % 5],
        Math.sin((menu ? t : (e.motion ?? 0)) * 8 + e.id),
        false,
        boss,
      );
    if (boss) ring(e.x, e.z, 1.35, 0xff5132);
    if (e.freeze > 0) ring(e.x, e.z, 0.66, 0x42ceff);
    else if (e.curse) ring(e.x, e.z, 0.72, 0xff42c3);
    else if (e.burn > t) ring(e.x, e.z, 0.62, 0xff6d1c);
    else if (e.shocked) ring(e.x, e.z, 0.62, 0x91ef44);
    else if (e.frost > t) ring(e.x, e.z, 0.62, 0xacebff);
  }
  for (const g of p.gems)
    part(
      2,
      g.x,
      0.39 + 0.12 * Math.sin(t * 3 + g.x),
      g.z,
      0.42,
      0.66,
      0.42,
      g.type ? 0xffc144 : g.value > 1 ? 0x56caff : 0x32ff99,
      t * 2,
    );
  for (const f of p.fx) {
    if (f.kind) continue;
    if (f.style) {
      const t = 1 - f.time / f.life,
        dx = f.u - f.x,
        dz = f.v - f.z,
        a = Math.atan2(dx, dz),
        bend = (f.bend || 0) * Math.sin(t * Math.PI) * 0.85,
        x = f.x + dx * t + bend * Math.cos(a),
        z = f.z + dz * t - bend * Math.sin(a),
        y = 1.03 + 0.15 * Math.sin(t * Math.PI),
        s = f.scale;
      if (f.style === "arrow" || f.style === "iceArrow") {
        const icy = f.style === "iceArrow";
        part(5, x, y, z, 0.09 * s, 0.09 * s, 1.03 * s, icy ? 0x52dcff : 0xffe2ac, a);
        part(
          2,
          x + 0.54 * s * Math.sin(a),
          y,
          z + 0.54 * s * Math.cos(a),
          0.38 * s,
          0.23 * s,
          0.49 * s,
          0xabfcff,
          a,
        );
        for (const sign of [-1, 1])
          part(
            5,
            x - 0.46 * s * Math.sin(a) + sign * 0.08 * s * Math.cos(a),
            y,
            z - 0.46 * s * Math.cos(a) - sign * 0.08 * s * Math.sin(a),
            0.11 * s,
            0.11 * s,
            0.35 * s,
            icy ? 0x82eeff : 0xff6246,
            a - sign * 0.48,
          );
      } else {
        const pellet = f.style === "pellet",
          drone = f.style === "drone";
        part(
          2,
          x,
          y,
          z,
          0.22 * s,
          0.22 * s,
          (pellet ? 0.32 : 0.65) * s,
          drone ? 0x72faff : 0xffed8b,
          a,
        );
        if (!pellet)
          part(
            5,
            x - 0.31 * s * Math.sin(a),
            y,
            z - 0.31 * s * Math.cos(a),
            0.09 * s,
            0.09 * s,
            0.37 * s,
            drone ? 0x4cafff : 0xff8c27,
            a,
          );
      }
      continue;
    }
    if (f.r) ring(f.x, f.z, f.r * (1 - f.time / f.life), f.col);
    else
      part(
        5,
        (f.x + f.u) / 2,
        1,
        (f.z + f.v) / 2,
        0.065 * (f.scale ?? 1),
        0.065 * (f.scale ?? 1),
        Math.hypot(f.u - f.x, f.v - f.z),
        f.col,
        Math.atan2(f.u - f.x, f.v - f.z),
      );
  }
  unit(
    p.x,
    p.z,
    p.angle,
    1.14 * (1 + 0.5 * (p.stats[111] || 0)),
    p.inv > 0 ? 0xfff6bf : 0xff7408,
    p.walk,
  );
  ring(p.x, p.z, 0.92, p.inv > 0 ? 0xffcf59 : 0x5effdd);
  for (let s of [-1, 1]) {
    const x = p.x + s * 1.7,
      z = p.z + Math.sin(t * 2 + s) * 0.45,
      y = 1.65 + Math.cos(t * 3) * 0.13;
    part(1, x, y, z, 0.88, 0.56, 0.73, 0xe6edf9);
    part(5, x, y, z + 0.32, 0.33, 0.18, 0.1, s === 1 ? 0x44ffe6 : 0xff9c27);
    part(0, x, y + 0.21, z, 1.2, 0.08, 0.2, 0x213544);
  }
  for (const m of batches) {
    m.instanceMatrix.needsUpdate = true;
    if (m.instanceColor) m.instanceColor.needsUpdate = true;
  }
  renderer.render(scene, camera);
  if (menu) ink.clearRect(0, 0, w, h);
  else drawSkills(p, w, h, radius);
}
