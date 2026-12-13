const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const { stripTypeScriptTypes } = require("node:module");
const { runInNewContext } = require("node:vm");

// Run the game with a clean in-memory save and no animation loop.
const source = ["save.ts", "game.ts"].map(name =>
  fs.readFileSync(path.join(__dirname, "../src", name), "utf8")
    .replace(/^import .*$/gm, "").replace(/^export /gm, "")
).join("\n");
const nodes = {};
const store = new Map();
const noop = () => {};
const context = {
  assert, nodes, structuredClone, performance,
  document: { getElementById: id => (nodes[id] ??= { style: {} }) },
  localStorage: {
    getItem: key => store.get(key) ?? null,
    setItem: (key, value) => store.set(key, value),
  },
  addEventListener: noop, setInterval: noop, requestAnimationFrame: noop,
};

function checkReload() {
  nodes.start.onclick();
  const schema = saveModel();
  assert.equal(schema.weapons, 12);
  const profiles = [
    { stats: {}, speed: 1, capacity: 30 },
    { stats: { 100: 1, 101: 1 }, speed: 1.3, capacity: 32 },
    { stats: { 100: 1, 101: 1, 103: 1, 106: 1 }, speed: 1.5, capacity: 33 },
  ];
  let count = 0;
  for (let gun = 0; gun < schema.weapons; gun++) {
    for (const hz of [30, 60, 120]) {
      for (const profile of profiles) {
        p = structuredClone(db.run);
        Object.assign(p, {
          gun, queue: [], cards: [], ammo: 0, reload: 1.5, reloadDuration: 1.5,
          stats: profile.stats, reloadKills: profile.stats[103] ? 4 : 0,
        });
        assert.ok(Math.abs(reloadSpeed() - profile.speed) < 1e-8);
        const frames = Math.ceil(1.5 * hz / profile.speed);
        for (let i = 1; i < frames; i++) {
          shoot(1 / hz, []);
          if (i === Math.floor(frames / 2)) {
            const file = encodeSave({ ...db, run: p }, schema);
            p = decodeSave(file, schema).data.run;
          }
          assert.equal(p.ammo, 0);
          assert.equal(p.reloads, 0);
        }
        shoot(1 / hz, []);
        assert.equal(p.ammo, profile.capacity);
        assert.equal(p.reload, 0);
        assert.equal(p.reloadKills, 0);
        assert.equal(p.reloads, 1);
        shoot(1 / hz, []);
        assert.equal(p.reloads, 1);
        count++;
      }
    }
  }
  // A live target stays in range across the last shot and the reload.
  p = fresh();
  Object.assign(p, { gun: 0, ammo: 1, side: 100, drone: 100 });
  spawn();
  const target = Object.assign(p.foes[0], {
    hp: 10000, max: 10000, x: 5, z: 0, d: 5, a: Math.PI / 2,
  });
  const step = () => shoot(1 / 60, [target]);
  step();
  assert.equal(p.reload, 1.5);
  for (let i = 1; i < 90; i++) step();
  assert.equal(p.shots, 1);
  step();
  assert.equal(p.reloads, 1);
  assert.equal(p.shots, 2, "fire on reload completion");
  assert.equal(p.ammo, 29);
  for (let i = 1; i < 10; i++) step();
  assert.equal(p.shots, 2);
  step();
  assert.equal(p.shots, 3, "six shots per second at 60 Hz");
  assert.equal(p.ammo, 28);

  // Check actual shot times, not just the interval assigned after firing.
  const rates = [6, 1.5, 2, 7, 1, 2, 10, 1.2, 0.8, 8, 0.9, 1.5];
  const cases = [
    [[], 1], [[9], 1.05], [[100], 1.05], [[105], 1.25],
    [[106], 1.15], [[107], 1.1], [[93], 0.84], [[110], 1.5],
    [[152], 1.4], [[105, 106, 107], 1.5], [[105, 93], 1.25 * 0.84],
  ];
  for (const [gun, rate] of rates.entries()) {
    for (const [ids, multiplier] of cases) {
      p = fresh();
      Object.assign(p, { gun, side: 100, drone: 100, fury: 15, eliteUntil: 30 });
      for (const id of ids) p.stats[id] = 1;
      spawn();
      const foe = Object.assign(p.foes[0], {
        hp: 1e7, max: 1e7, x: 5, z: 0, d: 5, a: Math.PI / 2,
      });
      const fire = () => shoot(1 / 60, [foe]);
      fire();
      let ticks = 0;
      for (let i = 1; i <= 12; i++) {
        const due = Math.ceil(60 * i / (rate * multiplier) - 1e-8);
        while (++ticks < due) {
          p.anim = ticks / 60;
          fire();
          assert.equal(p.shots, i, "early shot");
        }
        p.anim = ticks / 60;
        fire();
        assert.equal(p.shots, i + 1, "gun " + gun + " skills " + ids + " tick " + ticks);
      }
      for (let i = 0; i < 120; i++) shoot(1 / 60, []);
      fire();
      fire();
      assert.equal(p.shots, 14, "idle time must not queue extra shots");
    }
  }
  // 10 base * 2 boost * (1 + 12 * 25%) = 80 shots per game second.
  p = fresh();
  Object.assign(p, {gun: 6, stats: {105: 12, 136: 1}, boost: 10, side: 100, drone: 100});
  spawn();
  const highTarget = Object.assign(p.foes[0], {
    hp: 1e7, max: 1e7, x: 5, z: 0, d: 5, a: Math.PI / 2,
  });
  const rapid = () => shoot(1 / 60, [highTarget]);
  rapid();
  for (let tick = 1; tick <= 21; tick++) {
    rapid();
    assert.equal(p.shots, 1 + Math.floor(tick * 80 / 60));
  }
  assert.equal(p.ammo, 1);
  rapid();
  assert.equal(p.shots, 30);
  assert.equal(p.ammo, 0);
  assert.equal(p.reload, 1.5);
  assert.equal(p.fx.filter(f => f.kind === "meteor").length, 6);
  for (let i = 0; i < 90; i++) rapid();
  assert.equal(p.shots, 31);
  for (let i = 0; i < 60; i++) shoot(1 / 60, []);
  rapid();
  assert.equal(p.shots, 32);
  p.stats = {105: 10000};
  p.shot = 0;
  rapid();
  rapid();
  assert.equal(p.shots, 41);
  const fragile = {...highTarget, hp: 1, d: 1};
  const before = highTarget.hp;
  shoot(1 / 60, [fragile, highTarget]);
  assert.ok(fragile.hp <= 0 && highTarget.hp < before);
  assert.equal(p.shots, 49);
  assert.equal(p.ammo, 11);
  return count;
}
const count = runInNewContext(stripTypeScriptTypes(source) + "\n(" + checkReload + ")()", context);
console.log("PASS reload and save round trips:", count);
console.log("PASS attack timing and idle recovery: 12 x 11");
console.log("PASS 80/s, reload, retargeting and eight-shot tick limit");
