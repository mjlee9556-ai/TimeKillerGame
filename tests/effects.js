// Uses the same functions as game.ts. Fix the random draw only inside these cases.
const nativeRandom = Math.random;
Math.random = () => 0;
const approx = (x, y) =>
  assert.ok(Math.abs(x - y) < 1e-6, x + " expected " + y);
function setup(...ids) {
  p = fresh();
  p.gun = 0;
  p.queue = [];
  p.side = p.drone = 500;
  p.spawn = 10;
  for (const id of ids) p.stats[id] = 1;
  const foe = {
    x: 2,
    z: 0,
    a: Math.PI / 2,
    d: 2,
    kind: 0,
    type: "human",
    id: 1,
    hp: 1000,
    max: 1000,
    freeze: 0,
    slow: 0,
  };
  p.foes = [foe];
  return foe;
}
let e = setup(0, 11, 12, 13, 14, 130);
approx(rangeRatio(), 1.7);
ragePulse(30);
approx(e.hp, 984.4);
assert.equal(e.freeze, 2);
p.pulse = 0;
shoot(0, []);
approx(p.pulse, 1.5);
e = setup(90, 96, 97, 98);
e.hp = 40;
p.hp = 4;
p.lightCount = 149;
p.lightHeal = 199;
p.reload = 0.1;
shoot(0.1, []);
approx(e.hp, -11);
assert.equal(maxLife(), 6);
assert.equal(p.hp, 5);
e = setup(100, 101, 102, 103);
loot({ ...e });
approx(reloadSpeed(), 1.45);
p.reload = 1.4;
shoot(1, []);
assert.equal(p.ammo, 32);
approx(bulletPower(), 45);
assert.equal(p.reloadKills, 0);
p.anim = 1;
approx(bulletPower(), 30);
e = setup(105, 106, 107, 108);
p.foes.push({ ...e, x: 4, d: 4 });
shoot(0, p.foes);
approx(p.shot, 1 / 9);
assert.equal(p.ammo, 30);
assert.equal(capacity(), 31);
approx(p.foes[1].hp, 973);
approx(p.fx.find(f => f.style === "bullet").life, 0.12 / 1.15);
assert.ok(p.fx.some(f => f.cue === "spare"));
e = setup(7, 110, 111, 112);
assert.equal(maxLife(), 8);
approx(moveBonus(), -0.16);
takeHit();
approx(bulletPower(), 45);
approx(fireBonus(), 0.5);
p.anim = 15;
approx(fireBonus(), 0);
p.healAt = 90;
p.anim = 90;
timedEffects([], 30);
assert.equal(p.hp, 5);
e = setup(8, 115, 116, 117);
approx(pickup(), 5.4);
approx(rangeRatio(), 1.15);
p.ammo = 12;
p.gems = [{ x: 0, z: 0, type: 0, value: 1 }];
collect();
assert.equal(p.ammo, 13);
assert.ok(p.fx.some(f => f.cue === "refill"));
approx(moveBonus(), 0.35);
p.anim = 1;
approx(moveBonus(), 0);
e = setup(9, 120, 121);
approx(moveBonus(), 0.4);
approx(fireBonus(), 0.05);
p.heatAt = 1;
p.anim = 1;
timedEffects([e], 30);
assert.equal(e.flames.length, 1);
assert.ok(p.fx.some(f => f.cue === "heat"));
e.hp = e.max = 28;
p.walked = 19.99;
p.shot = 10;
held.add("KeyD");
tick(1 / 60);
held.clear();
assert.ok(p.walked < 1 && e.hp <= 0);
assert.ok(p.fx.some(f => f.cue === "gust"));
e = setup(125, 126, 127, 128, 129);
p.ammo = 20;
lightning(e, 9);
approx(e.hp, 973);
assert.ok(p.fx.some(f => Math.abs(f.r - 1.4) < 1e-8));
assert.equal(p.ammo, 22);
onBullet(e);
approx(e.hp, 967);
e = setup(130, 131, 132, 133);
onBullet(e);
assert.equal(e.freeze, 2);
approx(e.hp, 950);
p.ammo = 0;
shotEffects(e, [e], 30, 30);
approx(e.hp, 860);
assert.deepEqual(p.fx.filter(f => f.style === "iceArrow").map(f => f.bend), [-1, 0, 1]);
loot({ ...e });
assert.ok(p.fx.some(f => f.cue === "ice" && f.r === 3));
approx(e.hp, 760);
e.kind = 1;
e.freeze = 0;
onBullet(e);
approx(e.hp, 760);
approx(e.freeze, 0.4);
// Two overlapping buffs, timed by actual simulation ticks.
e = setup(110, 152);
p.eliteAt = 0.01;
p.shot = 100;
tick(1 / 60);
takeHit();
approx(fireBonus(), 0.9);
approx(bulletPower(), 45);
approx(reloadSpeed(), 1.4);
for (let i = 1; i <= 1800; i++) {
  p.anim += 1 / 60;
  approx(fireBonus(), (i < 900 ? 0.5 : 0) + (i < 1800 ? 0.4 : 0));
  approx(bulletPower(), i < 900 ? 45 : 30);
  approx(reloadSpeed(), i < 1800 ? 1.4 : 1);
}
// Test frame scheduling with the renderer stubbed out.
function render() {}
{
  const oldSpeed = db.speed;
  const labels = [1, 1.25, 1.5, 1.75, 2, 2.25, 2.5, 2.75, 3];
  for (const [index, label] of labels.entries()) {
    setup(110, 152);
    p.foes = [];
    p.fury = 15;
    p.eliteUntil = 30;
    db.speed = index;
    show("play", "");
    for (let i = 0; i < 20; i++) frame(prev + 100);
    assert.equal(nodes.rate.textContent, label + "×");
    approx(p.anim, 2.2 * label);
    approx(p.t, 2.2 * label);
    const pausedAt = p.anim;
    show("paused", "");
    frame(prev + 30000);
    approx(p.anim, pausedAt);
    approx(fireBonus(), 0.9);
    show("play", "");
    for (let i = 0; i < 20; i++) frame(prev + 100);
    approx(p.anim, 2 * pausedAt);
    assert.equal(transfer({...db, run: p}).speed, index);
  }
  console.log("PASS all 9 speed labels, 1.1 base, pause and saved speed");
  db.speed = oldSpeed;
}
e = setup(135);
for (let i = 0; i < 5; i++) shotEffects(e, [e], 30, 30);
assert.equal(p.fx.length, 0);
p.queue = ["레벨 업"];
p.cards = [136];
choose();
nodes.card0.onclick();
assert.equal(p.meteorShots, 0);
Math.random = () => 0.9; // Disable random enchant burns.
for (let i = 1; i <= 10; i++) {
  p.shot = 0;
  shoot(1 / 60, [e]);
  const meteors = p.fx.filter(f => f.kind === "meteor");
  assert.equal(meteors.length, Math.floor(i / 5));
  assert.equal(e.flames?.length ?? 0, meteors.length);
  approx(e.hp, 1000 - 30 * i - 18 * meteors.length);
  if (i === 4 || i === 5) {
    p = transfer({...db, run: p}).run;
    e = p.foes[0];
    assert.equal(p.meteorShots, i);
    if (i === 5) approx(p.fx.find(f => f.kind === "meteor").amount, 18);
  }
}
Math.random = () => 0;
e = setup(135, 136, 137, 138);
p.hp = 3;
onBullet(e);
p.meteorShots = 4;
shotEffects(e, [e], 30, 30);
approx(p.fx.find(f => f.kind === "meteor").amount, 30.6);
assert.equal(p.hp, 5);
assert.equal(e.flames.length, 2);
status(e, 1);
approx(e.hp, 954.1);
e = setup(140, 141, 142);
onBullet(e);
p.anim = 0.99;
status(e, 0.1);
approx(e.hp, 1000);
p.anim = 1;
status(e, 0.01);
approx(e.hp, 883);
assert.ok(p.fx.some(f => f.kind === "curse"));
assert.equal(transfer({...db, run: p}).run.fx.at(-1).kind, "curse");
e = setup(145, 146, 147);
approx(moveBonus(), 0.1);
timedEffects([e], 30);
approx(e.hp, 995.5);
assert.ok(p.fx.some(f => f.cue === "wind" && f.r === 2));
Math.random = () => 0.2;
takeHit();
approx(p.dodge, 0.3);
p.inv = 0;
takeHit();
assert.equal(p.hp, 4);
assert.equal(p.dodge, 0);
assert.ok(p.fx.some(f => f.cue === "dodge"));
e = setup(150, 151, 152, 153);
e.kind = 1;
hurt(e, 100);
approx(e.hp, 840);
loot({ ...e });
approx(bulletPower(), 33.6);
e.hp = 75;
hurt(e, 1);
assert.equal(e.hp, 0);
assert.ok(p.fx.some(f => f.cue === "execute"));
p.eliteAt = 0.01;
p.shot = 10;
tick(1 / 60);
approx(fireBonus(), 0.4);
approx(reloadSpeed(), 1.4);
e = setup(155, 156, 157);
p.ammo = 1;
p.foes.push({ ...e, x: -2, a: -Math.PI / 2 });
shoot(0, p.foes);
assert.equal(p.fx.filter((f) => f.style === "pellet").length, 10);
assert.ok(p.foes[1].hp < 970);
approx(bulletPower(), 27);
e = setup(91, 93, 94, 95);
p.foes.push({ ...e, x: 5, d: 5 });
shoot(0, p.foes);
approx(e.hp, 926.5);
approx(p.foes[1].hp, 926.5);
approx(e.x, 2.2);
approx(p.fx[0].scale, 1.4);
approx(p.shot, 1 / (6 * 0.84));
for (let gun = 0; gun < 12; gun++) {
  const foe = setup(93);
  p.gun = gun;
  fireVisual(p, foe);
  assert.ok(p.fx.length && p.fx.every(f => f.scale === 1.4));
}
e = setup(130, 135, 140, 108);
Math.random = () => 0.51;
shoot(0, [e]);
assert.equal(p.ammo, 29);
assert.ok(!e.freeze && !e.curse && !e.flames);
setup(0, 1, 2, 19, 83);
delete p.traitVersion;
upgradeSave();
upgradeSave();
assert.deepEqual(p.stats, { 0: 1 });
assert.equal(p.queue.length, 4);
Math.random = nativeRandom;

let verified = 0;
for (const { ids } of trees)
  for (const [pos, id] of ids.entries()) {
    setup();
    p.queue = ["레벨 업"];
    if (pos > 0) p.stats[ids[0]] = 1;
    if (pos >= 3) p.stats[ids[1]] = 1;
    if (pos === 4) p.stats[ids[3]] = 1;
    assert.ok(candidates("레벨 업").includes(id));
    p.cards = [id];
    choose();
    nodes.card0.onclick();
    assert.equal(stat(id), 1);
    assert.ok(!candidates("레벨 업").includes(id));
    tick(1 / 60);
    assert.ok(Number.isFinite(p.hp + p.shot + p.ammo));
    verified++;
  }
assert.equal(verified, 64);
console.log("Selected and ticked", verified, "skills");
