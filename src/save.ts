// Portable files are independent of the browser's localStorage key.
export const maxSaveBytes = 10 * 1024 * 1024;
const format = "afterglow.pc.save";
const version = 1;
const reasons = new Set([
  "시작 특성",
  "각성 결정",
  "레벨 업",
  "정예 특성",
  "보스 특성",
  "예약 강화",
  "특성 재선택",
]);
const number = (x, min = -1e12, max = 1e12) =>
  Number.isFinite(x) && x >= min && x <= max;
const int = (x, min = 0, max = Number.MAX_SAFE_INTEGER) =>
  Number.isSafeInteger(x) && x >= min && x <= max;
const list = (a, limit, test) =>
  Array.isArray(a) && a.length <= limit && a.every(test);
const record = (x) => !!x && typeof x === "object" && !Array.isArray(x);
const position = (x) => record(x) && number(x.x) && number(x.z);
const totals = (x) =>
  ["gold", "stone", "parts", "kills", "boss"].every((k) => int(x[k]));
const fixed = (a, n, min, max) =>
  list(a, n, (x) => int(x, min, max)) && a.length === n;

function validRun(r, model) {
  const skill = (id) => int(id) && Object.hasOwn(model.skills, id);
  if (
    !position(r) ||
    !totals(r) ||
    r.traitVersion !== 2 ||
    !int(r.gun, 0, model.weapons - 1) ||
    !int(r.stage, 0, 12) ||
    !int(r.endless, -1, r.stage) ||
    !number(r.t, 0, 9000) ||
    !int(r.lv, 1, 1e7) ||
    !number(r.xp, 0, 10 + 5 * (r.lv - 1)) ||
    !int(r.hp, 1, 1e8) ||
    !record(r.stats) ||
    !Object.entries(r.stats).every(
      ([id, rank]) => Object.hasOwn(model.skills, id) && int(rank, 1, 10000),
    )
  )
    return false;
  // Include all countdowns used in arithmetic. Negative cooldowns are valid.
  for (const [k, v] of Object.entries(model.initial)) {
    if (
      typeof v === "number" &&
      !number(r[k], -Number.MAX_SAFE_INTEGER, Number.MAX_SAFE_INTEGER)
    )
      return false;
    if (typeof v === "boolean" && typeof r[k] !== "boolean") return false;
  }
  for (const k of [
    "shieldWait",
    "shieldBolt",
    "shieldIce",
    "lightLife",
    "lightCount",
    "lightHeal",
    "afterReload",
    "discharge",
    "meteorShots",
    "dodge",
    "eliteKills",
    "eliteUntil",
    "fury",
    "healAt",
    "heatAt",
    "nextReserved",
    "reloadKills",
    "reserved",
    "swift",
    "walked",
    "windAt",
  ]) {
    if (k in r && !number(r[k])) return false;
  }
  const capacity =
    model.magazine + 2 * (r.stats[101] || 0) + (r.stats[106] || 0);
  if (
    !int(r.ammo, 0, capacity) ||
    !number(r.reload, 0, 1.5) ||
    (r.ammo === 0) !== r.reload > 0 ||
    r.reloadDuration < r.reload ||
    !int(r.rolls) ||
    !int(r.id) ||
    !int(r.shots) ||
    !number(r.anim, 0)
  )
    return false;
  if (
    !list(r.queue, 10000, (v) => reasons.has(v)) ||
    !list(r.cards, 3, skill) ||
    new Set(r.cards).size !== r.cards.length ||
    (!r.queue.length && r.cards.length) ||
    !list(r.lastCards ?? [], 3, (v) => int(v)) ||
    !list(
      r.items,
      10000,
      (item) =>
        Array.isArray(item) &&
        item.length === 2 &&
        int(item[0], 0, model.gear - 1) &&
        int(item[1], 1, 6),
    )
  )
    return false;
  if (
    r.strike !== null &&
    !(
      position(r.strike) &&
      number(r.strike.r, 0, 100) &&
      number(r.strike.life, 0.01) &&
      number(r.strike.time, 0)
    )
  )
    return false;
  return (
    list(r.props, 100, (o) => position(o) && int(o.kind, 0, 2)) &&
    list(
      r.gems,
      100000,
      (g) =>
        position(g) &&
        int(g.type, 0, 8) &&
        (g.type !== 0 || int(g.value, 1, 100)),
    ) &&
    list(
      r.foes,
      512,
      (e) =>
        position(e) &&
        typeof e.type === "string" &&
        Object.hasOwn(model.species, e.type) &&
        int(e.kind, 0, 3) &&
        int(e.id) &&
        number(e.hp, 0) &&
        number(e.max, 0.001) &&
        number(e.freeze) &&
        number(e.slow) &&
        ["motion", "burn", "curse"].every((k) => !(k in e) || number(e[k])) &&
        list(e.flames ?? [], 10000, (v) => number(v)),
    ) &&
    list(
      r.fx,
      50000,
      (f) =>
        position(f) &&
        (f.bend === undefined || number(f.bend, -1, 1)) &&
        (f.scale === undefined || number(f.scale, 0)) &&
        number(f.time, 0) &&
        (f.kind
          ? number(f.life, 0.001) &&
            (["pulse", "smitePulse"].includes(f.kind)
              ? number(f.r, 0)
              : ["bolt", "rage", "frost", "smite", "meteor", "curse"].includes(f.kind) &&
                number(f.amount))
          : f.r !== undefined
            ? number(f.r, 0)
            : number(f.u) &&
              number(f.v) &&
              (!f.style || (number(f.scale, 0) && number(f.life, 0.001)))),
    )
  );
}

function validProfile(data, model) {
  if (
    !record(data) ||
    !totals(data) ||
    !int(data.life, 0, 1e8) ||
    !int(data.power, 0, 1e8) ||
    !number(data.best, 0, 9000) ||
    data.speedVersion !== 2 ||
    !int(data.speed, 0, model.speeds - 1) ||
    !int(data.gun, 0, model.weapons - 1) ||
    !fixed(data.levels, model.weapons, 1, 100) ||
    !fixed(data.items, model.gear, 0, 6) ||
    !fixed(data.slots, model.gear, 0, 1e8) ||
    !["all", "god"].every((k) => !(k in data) || typeof data[k] === "boolean")
  )
    return false;
  const settings = data.settings;
  return (
    record(settings) &&
    Object.keys(model.defaults).every((k) => number(settings[k], 0.1, 50)) &&
    int(settings.life, 1, 50) &&
    settings.density <= 3 &&
    number(settings.maxZoom, 1.5, 3) &&
    (data.run == null || validRun(data.run, model))
  );
}

export function encodeSave(data, model, local = false) {
  if (!validProfile(data, model))
    throw Error(
      "저장 상태를 확인하세요. 이전 버전의 전투는 이어하기 후 다시 내보내세요.",
    );
  if (local) return JSON.stringify(data);
  return JSON.stringify({
    format,
    version,
    savedAt: new Date().toISOString(),
    data,
  });
}

export function decodeSave(text, model) {
  let file;
  try {
    file = JSON.parse(text);
  } catch {
    throw Error("JSON 파일을 읽을 수 없습니다.");
  }
  if (file?.format !== format) throw Error("잔광 세이브 파일을 선택하세요.");
  if (file.version !== version) throw Error("지원하지 않는 세이브 버전입니다.");
  if (
    typeof file.savedAt !== "string" ||
    !Number.isFinite(Date.parse(file.savedAt)) ||
    !validProfile(file.data, model)
  )
    throw Error("세이브 데이터가 손상되었거나 호환되지 않습니다.");
  return file;
}
