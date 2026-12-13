import { render } from "./view";
import { encodeSave, decodeSave, maxSaveBytes } from "./save";
const $ = (id) => document.getElementById(id)!;
const panel = $("panel"),
  hud = $("hud"),
  notice = $("notice");
// Scale elapsed play time only. Keep the saved speed index and fixed combat tick.
const baseGameSpeed = 1.1;
const speeds = [1, 1.25, 1.5, 1.75, 2, 2.25, 2.5, 2.75, 3];
const weapons =
  "자동소총 산탄총 석궁 냉각총 바주카포 유도탄발사기 화염방사기 플라즈마캐논 저격총 레이저총 레일건 입자광선기".split(
    " ",
  );
const gear = "헬멧 조끼 장갑 장화 목걸이 반지".split(" ");
const grades = "고급 희귀 영웅 전설 신화 초월".split(" ");
const districts = ["검역소", "폐쇄 도로", "동부 교차로", "황혼 지구"];
const defaults = {
  xp: 1,
  gold: 1,
  parts: 1,
  density: 1,
  hp: 1,
  enemySpeed: 1,
  damage: 1,
  speed: 1,
  life: 5,
  camera: 0.5,
  maxZoom: 2.1,
};
const labels =
  "경험치 골드 재료 적밀도 적체력 적속도 공격력 이동속도 기본Life 카메라반응 최대거리".split(
    " ",
  );
const key = "afterglow.pc.v1";
let db: any = {
  gold: 0,
  parts: 0,
  stone: 0,
  kills: 0,
  boss: 0,
  best: 0,
  gun: 0,
  levels: weapons.map(() => 1),
  slots: gear.map(() => 0),
  items: gear.map(() => 0),
  power: 0,
  life: 0,
  settings: { ...defaults },
  speed: 0,
};
let config = db.settings;
db.speedVersion = 2;
const rnd = (n) => Math.floor(Math.random() * n);
const pick = (a) => a[rnd(a.length)];
const clock = (t) =>
  String(Math.floor(t / 60)).padStart(2, "0") +
  ":" +
  String(Math.floor(t % 60)).padStart(2, "0");
let p: any,
  mode = "home",
  held = new Set<string>(),
  messageTimer,
  acc = 0;
function say(txt) {
  notice.textContent = txt;
  clearTimeout(messageTimer);
  messageTimer = setTimeout(() => (notice.textContent = ""), 2200);
}
const backupKey = key + ".backup";
let lastStored: string | null = null;
let pendingResult: any = null;
const combatModes = new Set(["play","paused","cards","boundary","config"]);

// Accept the same data as portable saves. Upgrade old local runs in isolation.
function readProfile(raw) {
  if (raw == null) return null;
  const old = {db, config, p};
  try {
    const data = JSON.parse(raw);
    if (!data.speedVersion) {
      data.speed = [0,1,2,2,3,4][data.speed] ?? 0;
      data.speedVersion = 2;
    }
    if (data.run && (data.run.traitVersion == null || data.run.traitVersion === 1)) {
      const r = data.run;
      if (!Array.isArray(r.queue) || !r.stats || !Number.isFinite(r.t) ||
          !Number.isInteger(r.hp) || !Number.isInteger(r.gun) ||
          Object.values(r.stats).reduce((s:number,n:any) =>
            s + (Number.isSafeInteger(n) && n > 0 ? n : Infinity), 0) > 10000) return null;
      db = data;
      config = db.settings;
      p = {...fresh(), ...r, traitVersion:r.traitVersion};
      upgradeSave();
      data.run = p;
    }
    encodeSave(data,saveModel());
    return data;
  } catch { return null; }
  finally { db = old.db; config = old.config; p = old.p; }
}

function boot() {
  let raw, backup;
  try {
    raw = localStorage.getItem(key) ?? null;
    backup = localStorage.getItem(backupKey) ?? null;
  } catch { return blocked("브라우저에서 저장소 접근을 허용한 후 다시 시도하세요."); }
  const primary = readProfile(raw);
  const fallback = primary ? null : readProfile(backup);
  if (!primary && (raw !== null || backup !== null)) {
    if (!fallback && !confirm("저장 기록과 정상 백업을 찾을 수 없습니다. 손상된 자료를 별도 보관하고 새로 시작할까요? 취소하면 기존 자료를 유지합니다.")) {
      return blocked("기존 자료를 그대로 두었습니다.", raw ?? backup);
    }
    try {
      if ((localStorage.getItem(key) ?? null) !== raw ||
          (localStorage.getItem(backupKey) ?? null) !== backup) return boot();
      // Never replace unreadable data before its exact bytes have been archived.
      const prefix = key + ".damaged." + Date.now() + "." + Math.random().toString(36).slice(2);
      if (raw !== null) localStorage.setItem(prefix, raw);
      if (!fallback && backup !== null) localStorage.setItem(prefix+".backup", backup);
      const restored = JSON.stringify(fallback || db);
      if (!fallback) localStorage.setItem(backupKey, restored);
      localStorage.setItem(key, restored);
      raw = restored;
    } catch { return blocked("저장 공간을 확보한 뒤 다시 시도하세요. 복구 대상은 보존했습니다.", raw ?? backup); }
  }
  lastStored = raw;
  db = primary || fallback || db;
  config = db.settings;
  home();
  if (primary && backup === null) {
    try { localStorage.setItem(backupKey, raw); }
    catch { say("첫 백업 실패 · 저장 공간을 확인하세요."); }
  }
  if (fallback) say("정상 백업에서 복구했습니다. 최근 진행 상황을 확인하세요.");
}
function blocked(message, raw = null) {
  show("recovery", "<h2>저장 기록 보호 중</h2><p>"+message+"</p>"+
    btn("retryBoot","다시 시도","main")+
    (raw !== null ? btn("rawSave","원본 내려받기") : ""));
  bind("retryBoot", boot);
  if (raw !== null) bind("rawSave", () => {
    const link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([raw],{type:"application/json"}));
    link.download = "Afterglow-damaged-"+Date.now()+".json";
    link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),30000);
  });
}
function save(candidate = db) {
  try {
    if ((localStorage.getItem(key) ?? null) !== lastStored) {
      say("저장 기록이 변경되었습니다. 내보내기로 보관 후 다른 탭을 확인하세요.");
      return false;
    }
    let next;
    try { next = encodeSave(candidate, saveModel(), true); }
    catch {
      say("저장 데이터 검사 실패 · 기존 기록을 유지했습니다.");
      return false;
    }
    if (next === lastStored) return true;
    if (lastStored !== null && localStorage.getItem(backupKey) !== lastStored)
      localStorage.setItem(backupKey,lastStored);
    localStorage.setItem(key,next);
    const first = lastStored === null;
    lastStored = next;
    if (first) {
      try { localStorage.setItem(backupKey,next); }
      catch { say("저장 완료 · 첫 백업 공간이 부족합니다."); }
    }
    return true;
  } catch {
    say("저장 실패 · 저장 공간과 접근 권한을 확인하고 다시 시도하세요.");
    return false;
  }
}
function commit(candidate) {
  if (!save(candidate)) return false;
  db = candidate;
  config = db.settings;
  return true;
}
function checkpoint() {
  if (!combatModes.has(mode)) return !pendingResult;
  return commit({...db,run:p});
}
function show(state, html) {
  mode = state;
  panel.className = state === "home" ? "home" : "";
  panel.innerHTML = html
    ? '<section class="' +
      (state === "home" ? "lobby" : "") +
      '">' +
      html +
      "</section>"
    : "";
  held.clear();
  acc = 0;
}
const btn = (id, name, cls = "") =>
  '<button class="' + cls + '" id="' + id + '">' + name + "</button>";
const bind = (id, fn) => ($(id).onclick = fn);
const magazine = 30;
function fresh() {
  return {
    x: 0,
    z: 0,
    angle: 2.6,
    walk: 0,
    t: 0,
    anim: 0,
    stage: 0,
    eliteAt: 120,
    final: false,
    endless: -1,
    hp: config.life + db.life + db.items[0] + Math.floor(db.slots[0] / 5),
    inv: 0,
    revived: false,
    foes: [],
    props: [],
    gems: [],
    fx: [],
    id: 0,
    spawn: 0,
    shot: 0,
    traitVersion: 2,
    shots: 0,
    ammo: magazine,
    reload: 0,
    reloadDuration: 0,
    reloads: 0,
    strike: null,
    strikeWait: 10,
    drone: 0,
    side: 0,
    pulse: 3,
    kills: 0,
    boss: 0,
    gold: 0,
    parts: 0,
    stone: 0,
    items: [],
    lv: 1,
    xp: 0,
    queue: ["시작 특성"],
    cards: [],
    stats: {},
    rolls: 3,
    choice: false,
    boost: 0,
    stop: 0,
  };
}
function landscape() {
  p.props = [];
  for (let x = -2; x <= 2; x++)
    for (let z = -2; z <= 2; z++) {
      const a = Math.round(p.x / 16) + x,
        b = Math.round(p.z / 16) + z;
      p.props.push({ x: a * 16 - 6, z: b * 16 - 4, kind: Math.abs(a + b) % 3 });
    }
}
function healthScale(seconds) {
  const rounds = seconds / 720;
  return 1 + 0.75 * rounds + 0.15 * rounds * rounds;
}
const baseHP = [28, 430, 1300, 2400];
const species = {
  human: { hp: 28, speed: 1.7 },
  beast: { hp: 46, speed: 1.92 },
  bird: { hp: 20, speed: 2.75 },
  turtle: { hp: 125, speed: 0.94 },
  centipede: { hp: 62, speed: 1.65 },
  frog: { hp: 84, speed: 1.05 },
  gargoyle: { hp: 98, speed: 1.42 },
};
function enemyBase(kind, type) {
  return kind ? baseHP[kind] : (species[type] ?? species.human).hp;
}
const densityFactor = () => (p.lv <= 5 ? 0.75 : 1);
// Each type ramps up over two minutes. Remaining slots are basic enemies.
const arrivals = [
  ["bird", 60, 0.14],
  ["turtle", 150, 0.08],
  ["frog", 210, 0.07],
  ["centipede", 300, 0.11],
  ["gargoyle", 420, 0.07],
] as const;
function randomType(seconds = p.t, roll = Math.random()) {
  for (const [type, start, share] of arrivals) {
    if (seconds < start) break;
    roll -= share * Math.min(1, (seconds - start) / 120);
    if (roll < 0) return type;
  }
  return roll < 0.18 ? "beast" : "human";
}
function spawnRate() {
  const rate =
    2 + Math.min(720, p.t) / 60 + Math.min(720, Math.max(0, p.t - 720)) / 120;
  return rate * densityFactor() * config.density;
}
function spawn(kind = 0, dist = 17 + Math.random() * 3) {
  const a = Math.random() * Math.PI * 2;
  const type = kind ? "human" : randomType();
  const hp = enemyBase(kind, type) * healthScale(p.t);
  p.foes.push({
    type,
    x: p.x + Math.sin(a) * dist,
    z: p.z + Math.cos(a) * dist,
    id: p.id++,
    hp,
    max: hp,
    kind,
    freeze: 0,
    slow: 0,
  });
}
function unlocked() {
  if (db.all) return weapons.map(() => true);
  return [
    true,
    db.kills >= 500,
    db.kills >= 1500,
    db.boss >= 10,
    db.best >= 720,
    db.best >= 1440,
    db.kills >= 10000,
    db.kills >= 50000,
    db.kills >= 5000,
    db.kills >= 30000,
    db.best >= 2160,
    db.best >= 3600,
  ];
}
const requirements = [
  "기본",
  "500킬",
  "1500킬",
  "보스 10회",
  "12분",
  "24분",
  "1만킬",
  "5만킬",
  "5천킬",
  "3만킬",
  "36분",
  "60분",
];
function wallet() {
  return (
    '<div class="stats">골드 <strong>' +
    db.gold +
    "</strong>　 부품 <strong>" +
    db.parts +
    "</strong>　 강화석 <strong>" +
    db.stone +
    "</strong></div>"
  );
}
function saveModel() {
  return {
    initial: fresh(),
    defaults,
    species,
    skills,
    magazine,
    weapons: weapons.length,
    gear: gear.length,
    speeds: speeds.length,
  };
}
function exportSave() {
  try {
    const snapshot = pendingResult?.data ?? (mode === "home" ? db : { ...db, run: p });
    const blob = new Blob([encodeSave(snapshot, saveModel())], {
      type: "application/json",
    });
    if (blob.size > maxSaveBytes) return say("저장 파일이 10MB를 초과합니다.");
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download =
      "Afterglow-" +
      new Date().toISOString().replace(/[:.]/g, "-") +
      ".save.json";
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 30000);
    say("세이브 파일을 다운로드합니다.");
  } catch (error) {
    say(error.message);
  }
}
async function importSave(file) {
  if (!file) return;
  if (file.size > maxSaveBytes)
    return say("10MB 이하인 세이브 파일을 선택하세요.");
  let parsed;
  const menu = $("loadFile");
  try {
    parsed = decodeSave(await file.text(), saveModel());
  } catch (error) {
    say(error.message);
    return;
  }
  if (mode !== "home" || $("loadFile") !== menu) return;
  const data = parsed.data,
    run = data.run;
  const summary = run
    ? clock(run.t) +
      " · Lv." +
      run.lv +
      " · " +
      weapons[run.gun] +
      " · Life " +
      run.hp
    : "진행 중인 전투 없음";
  if (
    !confirm(
      [
        "이 세이브를 불러올까요?",
        new Date(parsed.savedAt).toLocaleString("ko-KR"),
        summary,
        "골드 " +
          data.gold +
          " · 부품 " +
          data.parts +
          " · 강화석 " +
          data.stone,
        "",
        "현재 PC의 전투, 성장 기록과 설정이 모두 교체됩니다.",
        "기존 기록을 보관하려면 취소 후 먼저 내보내세요.",
      ].join("\n"),
    )
  )
    return;
  if (!commit(data)) return;
  home();
  say(
    run
      ? "불러오기 완료 · 이어하기를 누르세요."
      : "성장 기록과 설정을 불러왔습니다.",
  );
}
function home() {
  p = fresh();
  landscape();
  for (let i = 0; i < 42; i++) spawn(i === 0 ? 1 : 0, 4 + Math.random() * 8);
  hud.innerHTML = "";
  show(
    "home",
    "<small>AFTERGLOW　 /　 v0.1.1</small><h1>잔광<br><span>격리구역</span></h1><p>검역소에서 12분을 버티고 보스를 처치하세요.</p>" +
      wallet() +
      (db.run
        ? '<div class="row">' +
          btn("resume", "이어하기　" + clock(db.run.t), "main") +
          "</div>"
        : "") +
      '<div class="row"><select id="gun">' +
      weapons
        .map(
          (w, i) =>
            '<option value="' +
            i +
            '" ' +
            (i === db.gun ? "selected " : "") +
            (unlocked()[i] ? "" : "disabled") +
            ">" +
            w +
            " · " +
            (unlocked()[i] ? "Lv." + db.levels[i] : requirements[i]) +
            "</option>",
        )
        .join("") +
      "</select>" +
      btn("start", db.run ? "새 전투" : "전투 시작　→", db.run ? "" : "main") +
      '</div><div class="row">' +
      btn("shop", "영구 강화") +
      btn("codex", "스킬 도감") +
      btn("dev", "개발자 설정") +
      '</div><div class="row transfer">' +
      btn("exportSave", "세이브 내보내기") +
      btn("importSave", "세이브 불러오기") +
      '<input hidden type="file" id="loadFile" accept=".json,application/json">' +
      "</div><p>WASD / 방향키　이동　 ·　 ESC　일시정지<br>최고 생존 " +
      clock(db.best) +
      "　 /　 누적 " +
      db.kills +
      "킬</p>",
  );
  $("gun").onchange = () => {
    if (!commit({...db,gun:+$("gun").value})) $("gun").value = String(db.gun);
  };
  bind("exportSave", exportSave);
  const picker = $("loadFile") as HTMLInputElement;
  bind("importSave", () => picker.click());
  picker.onchange = () => {
    const file = picker.files?.[0];
    picker.value = "";
    void importSave(file);
  };
  if (db.run)
    bind("resume", () => {
      p = { ...fresh(), ...db.run, traitVersion: db.run.traitVersion };
      upgradeSave();
      db.gun = p.gun;
      render(p, false, 0, 1.5);
      proceed();
    });
  bind("shop", () => {
    if (db.run) return say("진행 중인 전투 정산 후 강화할 수 있습니다");
    shop();
  });
  bind("dev", () => settings(false));
  bind("codex", codex);
  bind("start", () => {
    if (db.run && !confirm("저장된 전투를 지우고 새로 시작할까요?")) return;
    p = fresh();
    p.gun = db.gun;
    landscape();
    for (let i = 0; i < Math.round(8 * spawnRate()); i++)
      spawn(0, 9 + Math.random() * 7);
    p.spawn = 1 / spawnRate();
    proceed();
  });
}
function shop() {
  const i = db.gun,
    l = db.levels[i];
  show(
    "shop",
    "<small>WORKSHOP</small><h2>영구 강화</h2>" +
      wallet() +
      '<div class="row">' +
      btn("pow", "공격력 +5% · " + (200 + db.power * 150) + " 골드") +
      btn("heart", "Life +1 · " + (800 + db.life * 800) + " 골드") +
      '</div><div class="row">' +
      btn("upgrade", weapons[i] + " Lv." + l + " · " + l * 4 + " 부품") +
      btn("refund", "초기화 · 90% 반환") +
      '</div><p>슬롯 강화 · 헬멧은 5단계마다 Life +1, 나머지는 차례로 피격 반격, 연사, 이동, 범위, 공격력을 높입니다.</p><div class="grid">' +
      gear
        .map((g, j) =>
          btn(
            "slot" + j,
            g +
              " +" +
              db.slots[j] +
              "<br>" +
              (grades[db.items[j] - 1] || "미장착") +
              " · " +
              (db.slots[j] + 1) * 5 +
              "석",
          ),
        )
        .join("") +
      "</div>" +
      btn("back", "돌아가기"),
  );
  function buy(currency, cost, action) {
    if (db[currency] < cost) return say("재료가 부족합니다");
    const draft = structuredClone(db);
    draft[currency] -= cost;
    action(draft);
    if (!commit(draft)) return;
    shop();
  }
  bind("pow", () => buy("gold", 200 + db.power * 150, (draft) => draft.power++));
  bind("heart", () => buy("gold", 800 + db.life * 800, (draft) => draft.life++));
  bind("upgrade", () =>
    l < 100 ? buy("parts", 4 * l, (draft) => draft.levels[i]++) : say("최대 레벨"),
  );
  bind("refund", () => {
    if (l > 1 && confirm("강화 부품의 90%를 반환합니다. 초기화할까요?"))
      buy("parts", 0, (draft) => {
        draft.parts += Math.floor(1.8 * l * (l - 1));
        draft.levels[i] = 1;
      });
  });
  gear.forEach((_, j) =>
    bind("slot" + j, () =>
      buy("stone", (db.slots[j] + 1) * 5, (draft) => draft.slots[j]++),
    ),
  );
  bind("back", home);
}
function settings(active) {
  const currencies = { gold: "골드", parts: "부품", stone: "강화석" };
  const keys = Object.keys(currencies);
  show(
    active ? "config" : "setup",
    '<small>DEVELOPER</small><h2>개발자 설정</h2><div id="balance">' +
      wallet() +
      '</div><div class="grid">' +
      keys
        .map(
          (k) =>
            "<label>" +
            currencies[k] +
            ' 추가량<input type="number" min="0" step="1" placeholder="0" id="grant-' +
            k +
            '"></label>',
        )
        .join("") +
      '</div><div class="row">' +
      btn("grant", "입력한 재화 즉시 지급") +
      '</div><br><small>전투 및 보상 설정</small><div class="grid">' +
      Object.keys(defaults)
        .map(
          (k, i) =>
            "<label>" +
            labels[i] +
            '<input type="number" id="set' +
            k +
            '" step=".1" value="' +
            config[k] +
            '"></label>',
        )
        .join("") +
      '</div><div class="row">' +
      btn("god", "무적 " + (db.god ? "ON" : "OFF")) +
      btn("all", "무기 전부 해금") +
      (active ? btn("warp", "다음 보스 직전") : "") +
      '</div><div class="row">' +
      btn("reset", "기본값") +
      btn("back", "적용하기", "main") +
      "</div>",
  );
  bind("grant", () => {
    const fields = keys.map((k) => $("grant-" + k));
    const amounts = fields.map((el) =>
      el.value === "" ? 0 : Number(el.value),
    );
    if (
      fields.some(
        (el, i) =>
          el.validity.badInput ||
          amounts[i] < 0 ||
          !Number.isSafeInteger(amounts[i]) ||
          !Number.isSafeInteger(db[keys[i]] + amounts[i]),
      )
    )
      return say("보유량을 포함해 안전한 범위의 양의 정수를 입력하세요");
    if (!amounts.some(Boolean)) return say("지급할 수량을 입력하세요");
    const draft = {...db};
    keys.forEach((k,i) => { draft[k] += amounts[i]; });
    if (!commit(draft)) return;
    fields.forEach(el => { el.value = ""; });
    $("balance").innerHTML = wallet();
    say("재화 지급 완료");
  });
  bind("god", () => {
    db.god = !db.god;
    $("god").textContent = "무적 " + (db.god ? "ON" : "OFF");
  });
  bind("all", () => {
    if (!commit({...db, all:true})) return;
    say("모든 주무기 해금");
  });
  bind("reset", () => {
    Object.assign(config, defaults);
    db.god = false;
    db.all = false;
    settings(active);
  });
  function apply() {
    for (const k of Object.keys(defaults)) {
      let v = Number($("set" + k).value);
      config[k] = Number.isFinite(v)
        ? Math.max(0.1, Math.min(50, v))
        : defaults[k];
    }
    config.life = Math.ceil(config.life);
    config.maxZoom = Math.max(1.5, Math.min(3, config.maxZoom));
    config.density = Math.min(config.density, 3);
    if (!save()) return;
    active ? pause() : home();
  }
  bind("back", apply);
  if (active)
    bind("warp", () => {
      if (!p.final) {
        p.t = Math.min(8998, (p.stage + 1) * 720 - 2);
        p.eliteAt = (p.stage + 1) * 720;
      }
      apply();
    });
}

const skills = {
  "0": [
    "격노",
    "공격 범위 +15% · 3초마다 민트색 원 안의 모든 적에게 공격력 20% 피해",
  ],
  "7": ["생명력", "최대 Life +1"],
  "8": ["자기장", "수집 반경 +30%"],
  "9": ["질주", "이동 +20% · 연사 +5%"],
  "11": ["살기", "사거리 +15% · 격노 피해 2배"],
  "12": [
    "마안",
    "사거리 +10% · 격노에도 탄환의 화상, 저주, 빙결과 감전 효과 적용",
  ],
  "13": ["응시", "사거리 +10% · 격노 발동 속도 +100%"],
  "14": ["통찰", "사거리 +20% · 범위 안의 적에게 주는 피해 +30%"],
  "78": [
    "신앙의 수호",
    "실드가 피격 1회를 막습니다. 깨진 실드는 90초 뒤 돌아옵니다.",
  ],
  "79": ["신의 축복", "실드가 있는 동안 이동과 재장전 속도가 25% 증가합니다."],
  "80": [
    "신성 충격",
    "실드가 있는 동안 매초 가까운 적 하나에 번개가 떨어져 공격력의 50% 피해를 줍니다.",
  ],
  "81": [
    "신성 수호",
    "실드 재생 속도 +100% · 기본 재생 시간이 45초로 줄어듭니다.",
  ],
  "82": [
    "얼음의 수호",
    "실드가 깨질 때와 유지 중 20초마다 주변에 얼음 폭발을 일으켜 공격력의 30% 피해를 주고 적을 얼립니다.",
  ],
  "90": [
    "징벌",
    "재장전 완료 시 공격 범위 안의 모든 적에게 공격력의 30%만큼 빛 피해",
  ],
  "91": ["강력 사격", "탄환 피해 +35% · 주 공격으로 일반 적을 0.2m 밀어냄"],
  "92": [
    "조각 분출",
    "적이 쓰러지면 주변으로 총알 조각 3개를 발사합니다. 각 조각은 일반 탄환 피해의 10%를 줍니다.",
  ],
  "93": ["대구경 총알", "탄환 피해 +45% · 크기 +40% · 발사 속도 −16%"],
  "94": [
    "사망의 수확",
    "탄환 피해 +15% · 추가 관통 1회 · 처치한 적은 관통 횟수를 소모하지 않습니다.",
  ],
  "95": ["궁극의 총알", "탄환 피해 +50% · 탄환 사거리 +30%"],
  "96": ["성심", "남은 Life 하나마다 징벌에 공격력의 35% 추가"],
  "97": ["성령", "징벌로 150마리 처치할 때마다 최대 Life +1 (최대 +3)"],
  "98": ["성은", "징벌로 200마리 처치할 때마다 Life 1 회복"],
  "100": ["빠른 장전", "장전 속도 +20% · 연사 +5%"],
  "101": ["출발 대기", "장전 속도 +10% · 탄창 +2발"],
  "102": ["환골탈태", "장전 속도 +10% · 장전 직후 1초 동안 탄환 피해 +50%"],
  "103": ["영혼의 탄창", "처치마다 장전 속도 +5% · 장전 완료 시 초기화"],
  "105": ["빠른 사격", "연사 +25%"],
  "106": ["경량 총알", "연사 및 탄속 +15% · 탄창 +1발"],
  "107": ["고무 총알", "한 번 튕기는 탄환 · 연사 +10% · 탄환 피해 −10%"],
  "108": ["기립 사격", "매 발사 시 33% 확률로 탄약 절약"],
  "110": ["격분", "Life를 잃으면 15초 동안 연사와 탄환 피해 +50%"],
  "111": ["거인", "최대 Life +2 · 크기 +50% · 이동 −16%"],
  "112": ["재생", "90초마다 Life 1 회복"],
  "115": ["영력 보충", "수집 반경 +20% · 경험치 보석마다 10% 확률로 1발 보충"],
  "116": ["습득 및 적용", "수집 반경 및 공격 범위 +15%"],
  "117": ["넘치는 생기", "수집 반경 +15% · 경험치 획득 후 1초 동안 이동 +35%"],
  "120": [
    "타오르는 불꽃",
    "이동 +10% · 매초 주변에 중첩 화상 (초당 공격력의 15%)",
  ],
  "121": [
    "바람의 속도",
    "이동 +10% · 20m 이동할 때마다 주변에 공격력 100%의 회오리",
  ],
  "125": ["번개의 지배", "두 번 발사할 때마다 공격력 30%의 낙뢰"],
  "126": ["번개 분열", "낙뢰 1개 추가"],
  "127": ["전력 충전", "번개가 적중하면 20% 확률로 1발 보충"],
  "128": ["번개의 대가", "낙뢰 피해 +50% · 타격 반경 +75%"],
  "129": [
    "감전",
    "낙뢰가 50% 확률로 감전 부여 · 이후 탄환 적중마다 공격력 20% 추가 피해",
  ],
  "130": ["얼음 인챈트", "탄환 적중 시 35% 확률로 2초 동결 (정예·보스 0.4초)"],
  "131": ["추위의 지배", "빙결된 일반 적에게 최대 체력의 5% 피해"],
  "132": ["서리 화살", "마지막 탄환 발사 시 공격력 100%의 얼음 화살 3개 추가"],
  "133": [
    "빙결 폭발",
    "얼어붙은 적이 죽으면 주변에 그 적 최대 체력의 10% 피해",
  ],
  "135": [
    "불꽃 인챈트",
    "탄환 적중 시 50% 확률로 중첩 화상 · 3초간 매초 공격력 15% · 유성은 별도 습득",
  ],
  "136": ["불꽃 유성", "획득 후 주 공격 5회마다 대상 1명에게 유성 낙하 · 공격력 60% 피해와 3초 화상"],
  "137": ["불꽃 정통", "화염 피해 +70%"],
  "138": ["난류", "화상을 입힐 때 0.1% 확률로 Life 1 회복"],
  "140": ["마도", "탄환이 25% 확률로 저주 부여 · 2초 후 공격력 200% 피해"],
  "141": ["재앙", "저주 지연 1초 단축 · 탄환 피해 100% 추가"],
  "142": ["쇠락", "저주 중인 적에게 피해 +30%"],
  "145": ["잔잔한 바람", "회피와 이동 +10%"],
  "146": ["폭풍 제어", "왕복하는 회오리가 0.5초마다 경로에 공격력 15% 피해"],
  "147": ["급격한 가스화", "피격마다 회피율 +30%p · 회피 성공 시 초기화"],
  "150": ["거인 자객", "정예·보스 피해 +30% · 탄퍼짐 −15°"],
  "151": [
    "살육의 쾌감",
    "정예·보스 피해 +15% · 정예·보스 처치마다 탄환 피해 +12% (최대 10회)",
  ],
  "152": [
    "강강약약",
    "정예·보스 피해 +15% · 등장 후 30초 동안 연사 및 장전 속도 +40%",
  ],
  "153": ["참살", "남은 체력 15% 미만인 적 처치 (정예·보스 7.5%)"],
  "155": ["이중 발사", "탄도 +1 · 확산 +5° · 탄환 피해 −10%"],
  "156": [
    "화려한 앙코르",
    "마지막 발에 탄환 피해 15%의 파편 10개를 사방으로 발사",
  ],
  "157": ["긴밀한 협력", "매번 뒤로 한 발 추가 발사"],
};
const trees = [
  { name: "대미지", ids: [91, 92, 93, 94, 95] },
  { name: "실드", ids: [78, 79, 80, 81, 82] },
  { name: "시야", ids: [0, 11, 12, 13, 14] },
  { name: "광명", ids: [90, 96, 97, 98] },
  { name: "장전", ids: [100, 101, 102, 103] },
  { name: "발사 속도", ids: [105, 106, 107, 108] },
  { name: "HP", ids: [7, 110, 111, 112] },
  { name: "줍기", ids: [8, 115, 116, 117] },
  { name: "이동 속도", ids: [9, 120, 121] },
  { name: "번개", ids: [125, 126, 127, 128, 129] },
  { name: "빙결", ids: [130, 131, 132, 133] },
  { name: "불꽃", ids: [135, 136, 137, 138] },
  { name: "암흑", ids: [140, 141, 142] },
  { name: "폭풍", ids: [145, 146, 147] },
  { name: "자객", ids: [150, 151, 152, 153] },
  { name: "수량", ids: [155, 156, 157] },
];
function upgradeSave() {
  if (p.traitVersion === 2) return;
  let refund = 0;
  for (const id of Object.keys(p.stats))
    if (!skills[id]) {
      refund += p.stats[id];
      delete p.stats[id];
    }
  p.cards = [];
  p.fields = [];
  p.queue = p.queue.map((x) => (x === "보스 스킬북" ? "보스 특성" : x));
  p.queue.push(...Array(refund).fill("특성 재선택"));
  p.hp = Math.min(p.hp, maxLife());
  p.traitVersion = 2;
}

function codex() {
  const list = trees;
  show(
    "codex",
    btn("back", "← 출격 준비") +
      "<h2>일반 특성 64 · 16계열</h2>" +
      list
        .map(
          (group) =>
            '<details class="stats"><summary style="cursor:pointer">' +
            group.name +
            "　" +
            group.ids.length +
            "</summary>" +
            group.ids
              .map(
                (id) =>
                  "<p><strong>" +
                  skills[id][0] +
                  "</strong>　" +
                  skills[id][1] +
                  "</p>",
              )
              .join("") +
            "</details>",
        )
        .join(""),
  );
  bind("back", home);
}
function available(i) {
  const ids = trees.find((t) => t.ids.includes(i)).ids;
  const pos = ids.indexOf(i);
  if (pos === 0 || stat(i)) return true;
  if (pos <= 2) return stat(ids[0]);
  if (pos === 3) return stat(ids[1]) || stat(ids[2]);
  return stat(ids[3]);
}
function diagram(i) {
  const tree = trees.find((t) => t.ids.includes(i));
  if (!tree) return '<div class="book">✦</div>';
  const points = [
    [60, 14],
    [100, 54],
    [20, 54],
    [60, 94],
    [60, 130],
  ];
  const nodes = tree.ids
    .map((id, k) => {
      const [x, y] = points[k];
      const fill =
        k === 4
          ? "#ff465c"
          : id === i
            ? "#ffc85a"
            : stat(id)
              ? "#50efd0"
              : "#34485b";
      return `<g transform="translate(${x} ${y}) rotate(45)">
      ${id === i ? '<rect x="-11" y="-11" width="22" height="22" fill="none" stroke="white" stroke-width="2"/>' : ""}
      <rect x="-7" y="-7" width="14" height="14" fill="${fill}" stroke="${id === i || stat(id) ? "white" : k === 4 ? "#ff8493" : "#7793a8"}"/>
      ${stat(id) ? '<circle r="3" fill="#102337"/>' : ""}</g>`;
    })
    .join("");
  return `<svg class="diamond" viewBox="0 -4 120 152" role="img" aria-label="${tree.name} ${["1", "2-1", "2-2", "3", "4"][tree.ids.indexOf(i)]}"><path d="M20 54L60 14L100 54${tree.ids.length >= 4 ? "L60 94L20 54" : ""}${tree.ids.length === 5 ? " M60 94V130" : ""}" stroke="#7793a8" stroke-width="2" fill="none"/>${nodes}</svg>`;
}
const stat = (i) => p.stats[i] || 0;
const growth = () => 1.01 ** p.stage;
const slot = (i) => db.slots[i] + db.items[i];
const maxLife = () =>
  Math.floor(
    (config.life +
      db.life +
      db.items[0] +
      Math.floor(db.slots[0] / 5) +
      stat(7) +
      2 * stat(111) +
      (p.lightLife || 0)) *
      growth(),
  );
const shielded = () => stat(78) > 0 && !(p.shieldWait > 0);
const rangeRatio = () =>
  (1 +
    0.15 * (stat(0) + stat(11) + stat(116)) +
    0.1 * (stat(12) + stat(13)) +
    0.2 * stat(14) +
    slot(4) * 0.02) *
  growth();
const attack = () =>
  30 *
  (1 + db.power * 0.05 + slot(5) * 0.03) *
  (1 + (db.levels[p.gun] - 1) * 0.025) *
  config.damage *
  growth();
const need = () => 10 + 5 * (p.lv - 1);
function proceed() {
  while (p.queue.length) {
    const pool = candidates(p.queue[0]);
    if (pool.length) return choose(pool);
    p.cards = [];
    p.queue.shift();
    p.reserved = (p.reserved || 0) + 1;
    say("모든 특성 습득 · 연장 후 강화 예약 ×" + p.reserved);
  }
  if (p.choice) return boundary();
  show("play", "");
  drawHud();
  checkpoint();
}
function candidates(reason) {
  let pool = trees.flatMap((t) => t.ids).filter(available);
  if (!p.stage) pool = pool.filter((i) => !stat(i));
  if (
    reason === "정예 특성" ||
    reason === "보스 스킬북" ||
    reason === "보스 특성"
  ) {
    const upper = pool.filter((i) =>
      trees.some((t) => t.ids.slice(1).includes(i)),
    );
    if (upper.length >= 3) return upper;
  }
  return pool;
}
function drawCards(pool, previous) {
  // Draw from eligible IDs without replacement. Avoid the last hand whenever possible.
  const remaining = [...pool];
  const hand = [];
  while (remaining.length && hand.length < 3) {
    const unseen = remaining.filter((id) => !previous.includes(id));
    const choices = unseen.length ? unseen : remaining;
    const id = pick(choices);
    hand.push(id);
    remaining.splice(remaining.indexOf(id), 1);
  }
  return hand;
}
function family(i) {
  const tree = trees.find((t) => t.ids.includes(i));
  return tree ? tree.name + " 계열" : "보스 스킬북";
}
function choose(pool = candidates(p.queue[0])) {
  const reason = p.queue[0];
  const history = reason === "보스 스킬북" ? "lastBooks" : "lastCards";
  if (!p.cards.length || p.cards.some((i) => !pool.includes(i))) {
    p.cards = drawCards(pool, p[history] || []);
  }
  p[history] = [...p.cards];
  show(
    "cards",
    "<small>LV. " +
      p.lv +
      "　 /　 " +
      clock(p.t) +
      "</small><h2>" +
      reason +
      '</h2><div class="grid" style="grid-template-columns:repeat(' +
      p.cards.length +
      ',1fr)">' +
      p.cards
        .map(
          (i, j) =>
            '<button class="card" id="card' +
            j +
            '"><small>' +
            (j + 1) +
            " - " +
            family(i) +
            (stat(i) ? " · 강화 +" + stat(i) : "") +
            "</small>" +
            diagram(i) +
            "<b>" +
            skills[i][0] +
            "</b><p>" +
            skills[i][1] +
            "</p></button>",
        )
        .join("") +
      "</div>" +
      btn("roll", "다시 뽑기　" + p.rolls) +
      "　 " +
      btn("pause", "일시정지"),
  );
  p.cards.forEach((i, j) =>
    bind("card" + j, () => {
      if (!stat(i)) {
        if (i === 0) p.pulse = 3;
        if (i === 13) p.pulse /= 2;
        if (i === 136) p.meteorShots = 0;
        if (i === 125) p.discharge = 0;
        if (i === 112) p.healAt = p.anim + 90;
        if (i === 120) p.heatAt = p.anim + 1;
      }
      const before = maxLife(),
        oldCap = capacity();
      p.stats[i] = stat(i) + 1;
      p.hp += maxLife() - before;
      if (!p.reload) p.ammo += capacity() - oldCap;
      p.cards = [];
      p.queue.shift();
      proceed();
    }),
  );
  $("roll").disabled =
    !p.rolls || reason === "보스 스킬북" || pool.length <= p.cards.length;
  bind("roll", () => {
    p.rolls--;
    p.cards = [];
    choose();
  });
  bind("pause", pause);
  checkpoint();
}
function pause() {
  show(
    "paused",
    "<small>" +
      clock(p.t) +
      "　 /　 " +
      p.kills +
      " KILLS</small><h2>일시정지</h2><p>" +
      Object.keys(p.stats)
        .map((i) => skills[i][0] + " ×" + stat(i))
        .join("　") +
      '</p><div class="row">' +
      btn("resume", "계속", "main") +
      btn("dev", "개발자 설정") +
      btn("save", "저장 후 나가기") +
      btn("finish", "정산 후 종료") +
      '</div><div class="row transfer">' +
      btn("exportSave", "세이브 내보내기") +
      "</div>",
  );
  bind("exportSave", exportSave);
  bind("resume", proceed);
  bind("save", () => {
    if (checkpoint()) home();
  });
  bind("dev", () => settings(true));
  bind("finish", () => finish("전투 종료"));
  checkpoint();
}
function dropGear(min = 0) {
  const j = rnd(6),
    tier = Math.min(
      6,
      min + 1 + Math.floor(-Math.log(1 - Math.random()) * 0.76),
    );
  p.items.push([j, tier]);
}
function milestone(k) {
  const amount = k === 13 ? 20 : k;
  p.gold += Math.round(amount * 1000 * config.gold);
  p.parts += Math.round(amount * 50 * config.parts);
  p.stone += Math.round(amount * 50 * config.parts);
  dropGear([0, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5][k - 1]);
}
function boundary() {
  const k = p.stage + 1;
  function next() {
    p.stage = k;
    p.final = false;
    p.choice = false;
    p.rolls += 3;
    p.hp = Math.min(maxLife(), p.hp + Math.ceil(maxLife() / 2));
    p.foes = [];
    p.strike = null;
    p.strikeWait = 6;
    p.fields = [];
    p.fx = [];
    p.spawn = 0;
    landscape();
    for (let i = 0; i < Math.round(8 * spawnRate()); i++)
      spawn(0, 10 + Math.random() * 9);
    p.spawn = 1 / spawnRate();
    proceed();
    say(
      districts[k % 4] +
        " · 생존 보너스 +" +
        ((growth() - 1) * 100).toFixed(2) +
        "%",
    );
  }
  if (p.endless >= 0 && (k - p.endless) % 2) return next();
  show(
    "boundary",
    "<small>AREA CLEAR　 /　 " +
      clock(p.t) +
      '</small><h2>구역 확보</h2><p>계속하면 최대 Life의 절반을 회복하고 능력치가 1% 증가합니다.</p><div class="row">' +
      btn("exit", "종료 및 정산") +
      btn(
        "next",
        p.endless >= 0 ? "계속" : k === 12 ? "마지막 6분" : "다음 12분",
        "main",
      ) +
      (p.endless < 0 && k < 12 ? btn("infinite", "무한모드 진행") : "") +
      '</div><div class="row transfer">' +
      btn("exportSave", "세이브 내보내기") +
      "</div>",
  );
  bind("exportSave", exportSave);
  bind("exit", () => finish("구역 확보"));
  bind("next", next);
  if ($("infinite"))
    bind("infinite", () => {
      p.endless = k;
      next();
    });
  checkpoint();
}
function finish(title) {
  if (mode === "result" || pendingResult) return;
  const rewards = {...p,items:[...p.items]};
  if (p.stage || p.choice) {
    const x = rnd(107);
    rewards.items.push([
      rnd(6),
      1 + [40, 70, 90, 100, 105].filter((v) => x >= v).length,
    ]);
  }
  clearTimeout(messageTimer);
  notice.textContent = "";
  const data = {...db,items:[...db.items],run:null,best:Math.max(db.best,p.t)};
  for (const [j,tier] of rewards.items) {
    if (data.items[j]) rewards.stone += Math.min(tier,data.items[j])*3;
    data.items[j] = Math.max(data.items[j],tier);
  }
  for (const k of ["gold","parts","stone","kills","boss"]) data[k] += rewards[k];
  pendingResult = {data,rewards,title};
  settle();
}
function settle() {
  if (!pendingResult) return;
  const {data,rewards,title} = pendingResult;
  if (!commit(data)) {
    hud.innerHTML = "";
    show("pending","<h2>정산 저장 대기</h2><p>창을 닫으면 이번 보상을 잃을 수 있습니다. 공간을 확보한 후 다시 시도하거나 정산 파일을 내보내세요.</p>"+
      btn("retryResult","저장 재시도","main")+btn("exportSave","정산 파일 내보내기"));
    bind("retryResult",settle);
    bind("exportSave",exportSave);
    return;
  }
  pendingResult = null;
  p = rewards;
  hud.innerHTML = "";
  show(
    "result",
    "<small>AFTER ACTION　 /　 LV." +
      p.lv +
      "</small><h2>" +
      title +
      "</h2><p>" +
      clock(p.t) +
      " 생존　·　" +
      p.kills +
      " 처치　·　보스 " +
      p.boss +
      '회</p><div class="stats">골드 +' +
      p.gold +
      "　 부품 +" +
      p.parts +
      "　 강화석 +" +
      p.stone +
      "<br>장비 " +
      p.items.length +
      "개 · 상위 등급 자동 장착<br>" +
      p.items.map(([j, t]) => grades[t - 1] + " " + gear[j]).join("　") +
      '</div><div class="row">' +
      btn("home", "출격 준비", "main") +
      btn("shop", "영구 강화") +
      "</div>",
  );
  bind("home", home);
  bind("shop", shop);
}
function burst(e, r, col, cue = "") {
  p.fx.push({ x: e.x, z: e.z, r, col, time: 0.37, life: 0.37, cue });
}
function heal(amount) {
  const before = p.hp;
  p.hp = Math.min(maxLife(), p.hp + amount);
  if (p.hp > before) burst(p, 1.3, 0x5cff93, "heal");
}
function projectile(a, b, style, scale = 1, bend = 0) {
  const life =
    (1 / (1 + 0.15 * stat(106))) *
    Math.max(0.12, Math.min(0.38, dist(a, b) / (style === "arrow" || style === "iceArrow" ? 28 : 46)));
  p.fx.push({ style, x: a.x, z: a.z, u: b.x, v: b.z, time: life, life, scale, bend });
}
function fireVisual(a, b) {
  const scale = 1 + 0.4 * stat(93);
  if (p.gun === 1) {
    const dx = b.x - a.x,
      dz = b.z - a.z;
    for (let i = -3; i <= 3; i++)
      projectile(
        a,
        { x: b.x + dz * i * spread(), z: b.z - dx * i * spread() },
        "pellet",
        scale,
      );
  } else if (p.gun === 2) projectile(a, b, "arrow", scale);
  else if (p.gun === 0 || p.gun === 8) projectile(a, b, "bullet", scale);
  else line(a, b, p.gun >= 8 ? 0x40faff : 0xffd552, scale);
}
function bulletPower() {
  return (
    attack() *
    [1, 3.3, 2.8, 0.75, 4.8, 2.3, 0.5, 3.5, 8.5, 0.65, 7, 3.6][p.gun] *
    Math.max(
      0.1,
      1 -
        0.1 * (stat(107) + stat(155)) +
        0.5 * (rageBuff() + active(p.afterReload) * stat(102)) +
        0.12 * (p.eliteKills || 0) * stat(151) +
        0.35 * stat(91) +
        0.45 * stat(93) +
        0.15 * stat(94) +
        0.5 * stat(95),
    )
  );
}
function fragments(origin) {
  const near = p.foes
    .filter((e) => e.hp > 0 && dist(e, origin) <= 5)
    .sort((a, b) => dist(a, origin) - dist(b, origin));
  for (let i = 0; i < 3; i++) {
    const a = origin.id + (i * 2 * Math.PI) / 3;
    const target = near[i];
    projectile(
      origin,
      target || {
        x: origin.x + 5 * Math.sin(a),
        z: origin.z + 5 * Math.cos(a),
      },
      "pellet",
    );
    if (target) {
      hurt(target, 0.1 * bulletPower() * stat(92));
      onBullet(target);
    }
  }
}
function line(a, b, col, scale = 1) {
  p.fx.push({ x: a.x, z: a.z, u: b.x, v: b.z, time: 0.105, col, scale });
}
const dist = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
function hurt(e, d) {
  const bonus =
    (e.curse ? 0.3 * stat(142) : 0) +
    (stat(14) && dist(e, p) <= 9 * rangeRatio() ? 0.3 * stat(14) : 0) +
    (e.kind ? 0.3 * stat(150) + 0.15 * (stat(151) + stat(152)) : 0);
  const damage = (d * (1 + bonus)) / config.hp;
  e.hp -= damage;
  if (stat(153) && e.hp > 0 && e.hp < e.max * (e.kind ? 0.075 : 0.15)) {
    e.hp = 0;
    burst(e, 1, 0xff577d, "execute");
  }
  return damage;
}
function skillHit(e, damage, kind, source = null) {
  const amount = hurt(e, damage);
  const life = kind === "meteor" ? 0.72 : kind === "bolt" ? 0.38 : 0.48;
  p.fx.push({
    kind,
    x: e.x,
    z: e.z,
    u: source?.x,
    v: source?.z,
    amount,
    time: life,
    life,
  });
}
function rageRadius() {
  return stat(0) ? 9 * rangeRatio() : 0;
}
function ragePulse(base) {
  const radius = rageRadius();
  p.fx.push({
    kind: "pulse",
    r: radius,
    x: p.x,
    z: p.z,
    life: 0.42,
    time: 0.42,
  });
  for (const e of p.foes)
    if (e.hp > 0 && dist(e, p) <= radius) {
      skillHit(e, base * 0.2 * stat(0) * (1 + stat(11)), "rage");
      if (stat(12)) onBullet(e);
    }
}
function area(e, r, d, col, cue = "") {
  burst(e, r, col, cue);
  for (const v of p.foes) if (dist(v, e) <= r) hurt(v, d);
}
const active = (t) => Number(t > p.anim + 1e-8);
const rageBuff = () => active(p.fury) * stat(110);
const eliteBuff = () => active(p.eliteUntil) * stat(152);
const capacity = () => magazine + 2 * stat(101) + stat(106);
const spread = () =>
  Math.max(0, 0.038 + (0.0873 * stat(155) - 0.262 * stat(150)) / 3);
const fireBonus = () =>
  0.25 * stat(105) +
  0.15 * stat(106) +
  0.1 * stat(107) +
  0.05 * (stat(9) + stat(100)) +
  0.5 * rageBuff() +
  0.4 * eliteBuff();
const moveBonus = () =>
  0.2 * stat(9) +
  0.1 * (stat(120) + stat(121) + stat(145)) +
  0.35 * active(p.swift) * stat(117) -
  0.16 * stat(111);
const pickup = () =>
  3 *
  (1 + 0.3 * stat(8) + 0.2 * stat(115) + 0.15 * (stat(116) + stat(117))) *
  growth();
function refill() {
  if (!p.reload && p.ammo < capacity()) {
    p.ammo++;
    burst(p, 0.7, 0x68e7ff, "refill");
  }
}
function ignite(e) {
  (e.flames ??= []).push(p.anim + 3);
  e.burn = p.anim + 3;
  if (stat(138) && Math.random() < 0.001 * stat(138))
    heal(1);
}
function freeze(e) {
  e.freeze = Math.max(e.freeze, e.kind ? 0.4 : 2);
  if (!e.kind && stat(131)) {
    e.hp -= e.max * 0.05 * stat(131);
    burst(e, 0.9, 0x9deeff, "ice");
  }
}
function onBullet(e) {
  if (e.hp <= 0) return;
  if (e.shocked) skillHit(e, attack() * 0.2 * stat(129), "bolt");
  if (stat(130) && Math.random() < 0.35) freeze(e);
  if (stat(135) && Math.random() < 0.5) ignite(e);
  if (stat(140) && !e.curse && Math.random() < 0.25)
    e.curse = p.anim + (stat(141) ? 1 : 2);
}
function status(e, dt, burnDamage = undefined) {
  if (e.flames?.length) {
    let kept = 0;
    for (const end of e.flames) if (end >= p.anim - 1e-8) e.flames[kept++] = end;
    e.flames.length = kept;
    hurt(e, (burnDamage ?? dt * attack() * 0.15) * kept * (1 + 0.7 * stat(137)));
  }
  if (e.curse && e.curse <= p.anim + 1e-8) {
    skillHit(e, attack() * 2 * stat(140) + bulletPower() * stat(141), "curse");
    e.curse = 0;
  }
}
function lightning(first, base) {
  const list = [
    first,
    ...p.foes.filter(
      (e) => e !== first && e.hp > 0 && dist(e, p) <= 9 * rangeRatio(),
    ),
  ];
  for (let i = 0; i <= stat(126); i++) {
    const target = list[i % list.length];
    const radius = 0.8 * (1 + 0.75 * stat(128));
    if (stat(128)) burst(target, radius, 0x95ceff);
    for (const e of p.foes) {
      if (e.hp <= 0 || dist(e, target) > radius) continue;
      skillHit(e, base * (1 + 0.5 * stat(128)), "bolt");
      if (stat(127) && Math.random() < 0.2) refill();
      if (stat(129) && Math.random() < 0.5) e.shocked = true;
    }
  }
}
function timedEffects(targets, base) {
  if (stat(112) && p.anim + 1e-8 >= (p.healAt ??= p.anim + 90)) {
    p.healAt += 90;
    heal(stat(112));
  }
  if (stat(120) && p.anim + 1e-8 >= (p.heatAt ??= p.anim + 1)) {
    p.heatAt++;
    burst(p, 4, 0xff833d, "heat");
    for (const e of targets) if (e.d <= 4) ignite(e);
  }
  if (stat(146) && p.anim >= (p.windAt || 0)) {
    p.windAt = p.anim + 0.5;
    const w = { x: p.x + 6 * Math.sin(p.anim * 2), z: p.z };
    area(w, 2, base * 0.15 * stat(146), 0x6defcf, "wind");
  }
}
function ray(angle, damage, style) {
  let nearest = null,
    d = 9 * rangeRatio() * (1 + 0.3 * stat(95));
  for (const e of p.foes)
    if (
      e.hp > 0 &&
      e.d <= d &&
      Math.cos(e.a - angle) > 0 &&
      Math.abs(Math.sin(e.a - angle) * e.d) < 0.75
    ) {
      nearest = e;
      d = e.d;
    }
  projectile(
    p,
    nearest || { x: p.x + d * Math.sin(angle), z: p.z + d * Math.cos(angle) },
    style,
  );
  if (nearest) {
    hurt(nearest, damage);
    onBullet(nearest);
  }
}
function shotEffects(first, targets, dmg, base) {
  if (stat(125) && (p.discharge = (p.discharge || 0) + 1) >= 2) {
    p.discharge = 0;
    lightning(first, 0.3 * base * stat(125));
  }
  if (stat(136) && (p.meteorShots = (p.meteorShots || 0) + 1) % 5 === 0) {
    skillHit(first, base * 0.6 * stat(136) * (1 + 0.7 * stat(137)), "meteor");
    ignite(first);
  }
  if (stat(107) && targets[1]) {
    projectile(first, targets[1], "bullet");
    hurt(targets[1], dmg);
    onBullet(targets[1]);
  }
  if (stat(157)) ray(first.a + Math.PI, dmg, "bullet");
  for (let j = 1; j <= stat(155); j++)
    ray(
      first.a + j * Math.max(0, 0.0873 * stat(155) - 0.262 * stat(150)),
      dmg,
      "bullet",
    );
  if (p.ammo === 0) {
    if (stat(156))
      for (let j = 0; j < 10; j++)
        ray((j * Math.PI) / 5, bulletPower() * 0.15 * stat(156), "pellet");
    if (stat(132))
      for (let j = 0; j < 3; j++) {
        const e = targets[j % targets.length];
        projectile(p, e, "iceArrow", 1, j - 1);
        hurt(e, base * stat(132));
      }
  }
}
function shoot(dt, targets) {
  const gun = p.gun,
    base = attack();
  let first = targets[0];
  // Only a running cooldown can carry a partial tick into the next shot.
  const carryTime = p.reload <= 0 && p.shot > 1e-8;
  if (p.reload > 0 && (p.reload -= dt * reloadSpeed()) <= 1e-8) {
    p.reload = 0;
    p.ammo = capacity();
    p.reloadKills = 0;
    p.afterReload = p.anim + 1;
    p.reloads++;
    if (stat(90)) {
      const r = 9 * rangeRatio();
      p.fx.push({
        kind: "smitePulse",
        r,
        x: p.x,
        z: p.z,
        life: 0.5,
        time: 0.5,
      });
      for (const e of p.foes)
        if (e.hp > 0 && dist(e, p) <= r) {
          skillHit(
            e,
            base * (0.3 * stat(90) + 0.35 * stat(96) * p.hp),
            "smite",
          );
          if (e.hp <= 0) {
            if (
              stat(97) &&
              (p.lightCount = (p.lightCount || 0) + 1) % 150 === 0
            ) {
              if ((p.lightLife || 0) < 3) burst(p, 1.5, 0xffda62, "maxLife");
              p.lightLife = Math.min(3, (p.lightLife || 0) + 1);
            }
            if (stat(98) && (p.lightHeal = (p.lightHeal || 0) + 1) % 200 === 0)
              heal(1);
          }
        }
    }
  }
  p.shot -= dt;
  p.drone -= dt;
  p.side -= dt;
  if (stat(0)) {
    p.pulse -= dt;
    if (p.pulse <= 1e-8) {
      p.pulse += 3 / (1 + stat(13));
      ragePulse(base);
    }
  }
  const ready = p.reload <= 0 && p.shot <= 1e-8;
  const needsTarget = ready || p.drone <= 0 || p.side <= 0;
  if (needsTarget || (stat(120) && p.anim + 1e-8 >= p.heatAt))
    targets.sort((a, b) => a.d - b.d);
  timedEffects(targets, base);
  if (!needsTarget) return;
  first = targets.find((e) => e.hp > 0);
  if (!first) return;
  if (p.drone <= 0) {
    projectile({ x: p.x - 1.7, z: p.z }, first, "drone");
    hurt(first, base);
    p.drone = 0.85;
  }
  if (p.side <= 0) {
    const v = targets.find((e) => e.kind && e.hp > 0) || first;
    projectile(p, v, "drone");
    hurt(v, base * 2);
    p.side = 1.35;
  }
  // Match the reload tolerance when a cooldown ends on a fixed tick.
  if (!ready) return;
  const interval = Math.max(1 / 480,
    1 /
    (Math.max(0.2, 1 - 0.16 * stat(93)) *
      [6, 1.5, 2, 7, 1, 2, 10, 1.2, 0.8, 8, 0.9, 1.5][gun] *
      (1 + fireBonus() + slot(2) * 0.03) *
      growth() *
      (p.boost > 0 ? 2 : 1)));
  p.shot = carryTime ? Math.min(0, p.shot) : 0;
  // Bound work even for extreme imported levels. Never bank time without a target.
  for (let n = 0; n < 8 && p.shot <= 1e-8 && !p.reload; n++) {
    if (targets.some(e => e.hp <= 0)) targets = targets.filter(e => e.hp > 0);
    if (!targets.length) break;
    p.shot += interval;
    firePrimary(targets, base, gun);
  }
  if (p.shot < 0) p.shot = 0;
}
function firePrimary(targets, base, gun) {
  const first = targets[0];
  p.angle = Math.atan2(first.x - p.x, first.z - p.z);
  const dmg = bulletPower();
  p.shots++;
  if (stat(108) && Math.random() < 0.33)
    burst(p, 0.6, 0xffd568, "spare");
  else if (--p.ammo === 0)
    p.reload = p.reloadDuration = 1.5;
  shotEffects(first, targets, dmg, base);
  for (const v of [first]) {
    fireVisual(p, v);
    hurt(v, dmg);
    onBullet(v);
    if (stat(91) && !v.kind) {
      v.x += Math.sin(v.a) * 0.2 * stat(91);
      v.z += Math.cos(v.a) * 0.2 * stat(91);
    }
    if (stat(94) && gun < 8) {
      let left = stat(94) + (v.hp <= 0 ? 1 : 0),
        prev = v;
      for (const e of targets) {
        if (left <= 0) break;
        if (
          e.hp <= 0 ||
          e.d <= v.d ||
          Math.cos(e.a - v.a) <= 0 ||
          Math.abs(Math.sin(e.a - v.a) * e.d) > 0.65
        )
          continue;
        projectile(prev, e, gun === 2 ? "arrow" : "bullet");
        hurt(e, dmg);
        onBullet(e);
        prev = e;
        if (e.hp > 0) left--;
      }
    }
    if (gun === 0) v.slow = Math.max(v.slow, 0.45);
    if (gun === 1)
      for (const e of targets)
        if (dist(e, p) < 4) {
          e.x += Math.sin(e.a);
          e.z += Math.cos(e.a);
        }
    if (gun === 2 || gun === 3)
      v.freeze = Math.max(v.freeze, gun === 2 ? 1 : 0.22);
    if (gun >= 4 && gun <= 7)
      area(v, gun === 4 ? 3.6 : 2.35, dmg * 0.4, 0xffac38);
    if (gun === 7)
      for (const e of targets)
        if (dist(v, e) < 4) {
          e.x += (v.x - e.x) * 0.4;
          e.z += (v.z - e.z) * 0.4;
        }
    if (gun >= 8) {
      const a = Math.atan2(v.x - p.x, v.z - p.z);
      if (gun !== 8)
        line(
          p,
          { x: p.x + 14 * Math.sin(a), z: p.z + 14 * Math.cos(a) },
          0x59eeff,
          1 + 0.4 * stat(93),
        );
      for (const e of targets)
        if (
          e !== v &&
          Math.cos(e.a - a) > 0 &&
          Math.abs(Math.sin(e.a - a) * e.d) < 0.85
        ) {
          hurt(e, dmg);
          onBullet(e);
        }
    }
  }
}
function loot(e) {
  p.kills++;
  if (stat(92)) fragments(e);
  if (stat(103)) p.reloadKills = (p.reloadKills || 0) + 1;
  if (stat(151) && e.kind) p.eliteKills = Math.min(10, (p.eliteKills || 0) + 1);
  if (stat(133) && e.freeze > 0) area(e, 3, e.max * 0.1 * stat(133), 0x9deeff, "ice");
  if (e.kind >= 2) p.boss++;
  p.gold += Math.round((e.kind ? 100 * e.kind : 1 + rnd(3)) * config.gold);
  if (e.kind || rnd(50) === 0) {
    const amount = Math.round((e.kind ? e.kind * 8 : 1) * config.parts);
    p.parts += amount;
    p.stone += amount;
  }
  if (e.kind >= 2 || (e.kind && Math.random() < 0.3)) dropGear();
  p.gems.push({ x: e.x, z: e.z, value: [1, 20, 50, 100][e.kind], type: 0 });
  if (Math.random() < 0.008)
    p.gems.push({ x: e.x + 0.4, z: e.z, type: 1 + rnd(8) });
  if (e.kind) p.queue.push(e.kind === 1 ? "정예 특성" : "보스 특성");
  if (e.kind === 3) {
    dropGear();
    milestone(p.stage + 1);
    p.choice = true;
  }
}
function collect() {
  const magnet = p.anim % 12 < 0.1;
  const reach = pickup();
  p.gems = p.gems.filter((g) => {
    if ((magnet && !g.type) || dist(g, p) < reach) g.pull = true;
    if (!g.pull) return true;
    g.x += (p.x - g.x) * 0.15;
    g.z += (p.z - g.z) * 0.15;
    if (dist(g, p) > 0.7) return true;
    if (!g.type) {
      p.xp += g.value * config.xp * growth();
      if (stat(115) && Math.random() < 0.1) refill();
      if (stat(117)) p.swift = p.anim + 1;
    } else {
      say(
        [
          "",
          "각성 결정",
          "자석",
          "Life 회복",
          "폭주",
          "시간 정지",
          "광역 폭발",
          "무적",
          "보급품",
        ][g.type],
      );
      switch (g.type) {
        case 1:
          p.queue.push("각성 결정");
          break;
        case 2:
          p.gems.forEach((v) => (v.pull = true));
          break;
        case 3:
          p.hp = Math.min(maxLife(), p.hp + 1);
          break;
        case 4:
          p.boost = 10;
          break;
        case 5:
          p.stop = 5;
          break;
        case 6:
          area(p, 20, attack() * 6, 0xffdd44);
          break;
        case 7:
          p.inv = 6;
          break;
        case 8:
          p.parts += 10;
          p.gold += 100;
      }
    }
    return false;
  });
  while (p.xp >= need()) {
    p.xp -= need();
    p.lv++;
    p.queue.push("레벨 업");
  }
}
const reloadSpeed = () =>
  blessing() +
  0.2 * stat(100) +
  0.1 * (stat(101) + stat(102)) +
  0.05 * (p.reloadKills || 0) * stat(103) +
  0.4 * eliteBuff();
const blessing = () => (shielded() ? 1 + 0.25 * stat(79) : 1);
const recovery = () => Math.max(1, stat(78)) * (1 + stat(81));
function frostWave() {
  burst(p, 6, 0x8deaff);
  for (const e of p.foes)
    if (e.hp > 0 && dist(e, p) <= 6) {
      skillHit(e, attack() * 0.3 * stat(82), "frost");
      freeze(e);
    }
}
function updateShield(dt) {
  if (!stat(78)) return;
  if (p.shieldWait > 0) {
    p.shieldWait -= dt * recovery();
    if (p.shieldWait <= 1e-8) {
      p.shieldWait = 0;
      burst(p, 1.6, 0x6dfbff);
    }
    return;
  }
  if (stat(80)) {
    p.shieldBolt = (p.shieldBolt ?? 1) - dt;
    if (p.shieldBolt <= 1e-8) {
      p.shieldBolt += 1;
      let nearest = null,
        r = 9 * rangeRatio();
      for (const e of p.foes) {
        const d = dist(e, p);
        if (e.hp > 0 && d <= r) {
          nearest = e;
          r = d;
        }
      }
      if (nearest) lightning(nearest, attack() * 0.5 * stat(80));
    }
  }
  if (stat(82)) {
    p.shieldIce = (p.shieldIce ?? 20) - dt;
    if (p.shieldIce <= 1e-8) {
      p.shieldIce += 20;
      frostWave();
    }
  }
}
function takeHit() {
  if (p.inv > 0 || db.god) return false;
  if (
    (stat(145) || p.dodge) &&
    Math.random() < 0.1 * stat(145) + (p.dodge || 0)
  ) {
    p.dodge = 0;
    p.inv = 0.5;
    burst(p, 1.5, 0xbbffff, "dodge");
    return false;
  }
  p.inv = 2;
  if (shielded()) {
    p.shieldWait = 90;
    p.shieldBolt = 1;
    p.shieldIce = 20;
    burst(p, 1.8, 0x57dfff);
    if (stat(82)) frostWave();
  } else {
    p.hp--;
    if (stat(110)) p.fury = p.anim + 15;
    if (stat(147)) p.dodge = (p.dodge || 0) + 0.3 * stat(147);
    burst(p, 2, 0xff3131);
    if (slot(1)) area(p, 3, attack() * 0.3 * slot(1), 0x6beec9);
    if (p.hp <= 0) {
      if (p.revived) {
        finish("전투 종료");
        return true;
      }
      p.revived = true;
      p.hp = Math.ceil(maxLife() / 2);
      say("긴급 부활 · Life 50%");
    }
  }

  return false;
}
// A launched strike stays at the original target, even if the caster dies.
function enemyStrike(dt) {
  if (p.stop > 0) return false;
  if (p.strike) {
    const h = p.strike;
    h.time -= dt;
    if (h.time > 1e-8) return false;
    p.strike = null;
    burst(h, h.r, 0xff3929);
    return dist(h, p) <= h.r && takeHit();
  }
  p.strikeWait = Math.max(0, p.strikeWait - dt);
  if (p.strikeWait > 0) return false;
  const ready = (e) => e.hp > 0 && e.freeze <= 0 && dist(e, p) <= 18;
  const caster =
    p.foes.find((e) => e.kind && ready(e)) ||
    p.foes.find((e) => e.type === "gargoyle" && ready(e));
  if (caster) {
    line(caster, p, 0xff452d);
    p.strike = {
      x: p.x,
      z: p.z,
      r: caster.kind ? 3 : 2.2,
      time: 1.6,
      life: 1.6,
    };
    p.strikeWait = caster.kind ? 3.5 : 9 - 4 * Math.min(1, p.t / 720);
  }
  return false;
}
function tick(dt) {
  p.anim += dt;
  updateShield(dt);
  if (!p.final) p.t += dt;
  if (p.t >= 9000) {
    p.t = 9000;
    milestone(13);
    finish("150분 생존 성공");
    return;
  }
  if (p.t >= p.eliteAt) {
    const minute = (p.eliteAt / 60) % 12;
    if (minute === 0) {
      p.final = true;
      p.t = p.eliteAt;
    }
    spawn(minute === 0 ? 3 : minute === 6 ? 2 : 1, 11);
    if (stat(152)) p.eliteUntil = p.anim + 30;
    p.eliteAt += 120;
  }
  let live = 0;
  for (const f of p.fx) if ((f.time -= dt) > 0) p.fx[live++] = f;
  p.fx.length = live;
  p.inv -= dt;
  p.boost -= dt;
  p.stop -= dt;
  const down = (a, b) => Number(held.has(a) || held.has(b));
  const dx = down("KeyD", "ArrowRight") - down("KeyA", "ArrowLeft"),
    dz = down("KeyS", "ArrowDown") - down("KeyW", "ArrowUp");
  const step =
    (dt *
      6 *
      blessing() *
      config.speed *
      Math.max(0.2, 1 + moveBonus() + slot(3) * 0.02) *
      growth()) /
    (Math.hypot(dx, dz) || 1);
  const oldX = p.x,
    oldZ = p.z;
  p.x += dx * step;
  p.z += dz * step;
  p.walk = dx || dz ? Math.sin(p.anim * 13) : 0;
  landscape();
  for (const o of p.props) {
    const w = o.kind ? 1 : 1.5,
      h = o.kind ? 1 : 2.6;
    const x = p.x - o.x,
      z = p.z - o.z;
    if (Math.abs(x) < w && Math.abs(z) < h) {
      if (w - Math.abs(x) < h - Math.abs(z)) p.x = o.x + (x >= 0 ? w : -w);
      else p.z = o.z + (z >= 0 ? h : -h);
    }
  }
  if (stat(121)) {
    p.walked = (p.walked || 0) + Math.hypot(p.x - oldX, p.z - oldZ);
    if (p.walked >= 20) {
      p.walked -= 20;
      area(p, 5, attack() * stat(121), 0x70eeef, "gust");
    }
  }
  const rate = spawnRate();
  p.spawn = Math.max(-dt, p.spawn - dt);
  if (p.spawn <= 0 && p.foes.length < Math.min(480, 19 * rate)) {
    spawn();
    p.spawn += 1 / rate;
  }
  const targets = [],
    cells = new Map();
  const scale = healthScale(p.t);
  const burnDamage = dt * attack() * 0.15;
  const reach = 9 * rangeRatio() * (1 + 0.3 * stat(95));
  const speedScale = Math.min(1.2, 1 + p.t / 18000);
  for (const e of p.foes) {
    const max = enemyBase(e.kind, e.type) * scale;
    if (max !== e.max) {
      e.hp *= max / e.max;
      e.max = max;
    }
    const dx = e.x - p.x, dz = e.z - p.z;
    e.a = Math.atan2(dx, dz);
    if (dx * dx + dz * dz > 28 * 28) {
      e.x = p.x + 18 * Math.sin(e.a);
      e.z = p.z + 18 * Math.cos(e.a);
    }
    e.freeze -= dt;
    status(e, dt, burnDamage);
    if (e.hp <= 0) continue;
    e.slow -= dt;
    if (p.stop <= 0 && e.freeze <= 0) {
      const speed = e.kind ? 2.2 : (species[e.type] ?? species.human).speed;
      e.motion = (e.motion ?? 0) + dt;
      const stride =
        e.type === "frog"
          ? Math.max(0, Math.sin(e.motion * 4 + e.id)) * Math.PI
          : 1;
      const v =
        dt * config.enemySpeed * speed * stride * speedScale * (e.slow > 0 ? 0.5 : 1);
      e.x -= Math.sin(e.a) * v;
      e.z -= Math.cos(e.a) * v;
      // All cells are within 28 units of the player.
      const key = Math.floor(e.x) * 128 + Math.floor(e.z);
      const other = cells.get(key);
      if (other) {
        e.x += (e.x - other.x) * 0.16;
        e.z += (e.z - other.z) * 0.16;
      }
      cells.set(key, e);
      e.d = dist(e, p);
      if (e.d < (e.kind ? 1.35 : 0.8) && takeHit()) return;
    } else {
      e.d = dist(e, p);
    }
    e.a = Math.atan2(e.x - p.x, e.z - p.z);
    if (e.d <= reach) targets.push(e);
  }
  if (enemyStrike(dt)) return;
  shoot(dt, targets);
  collect();
  // Resolve secondary kills from death explosions before the next region starts.
  while (p.foes.some((e) => e.hp <= 0)) {
    const dead = p.foes.filter((e) => e.hp <= 0);
    p.foes = p.foes.filter((e) => e.hp > 0);
    for (const e of dead) loot(e);
  }
  if (
    p.stage &&
    p.reserved > 0 &&
    p.anim >= (p.nextReserved || 0) &&
    !p.queue.length &&
    !p.choice
  ) {
    p.reserved--;
    p.nextReserved = p.anim + 15;
    p.queue.push("예약 강화");
  }
  if (p.queue.length || p.choice) proceed();
}
function drawHud() {
  hud.innerHTML =
    '<div id="buffs"></div><div id="events"></div>' +
    '<div class="top"><div id="hp" class="hp"></div><span class="clock" id="timer"></span><span>' +
    btn("rate", "") +
    " " +
    btn("pause", "Ⅱ") +
    '</span></div><div class="bar"><div id="xp"></div><b id="xpText"></b></div><div id="boss"></div><div class="foot" id="info"></div><div class="foot" style="left:auto;right:24px;min-width:144px;text-align:center;font-variant-numeric:tabular-nums" id="mag"><span id="ammo"></span><div style="background:#364659;margin-top:6px"><div id="charge" style="height:4px;background:currentColor"></div></div></div>';
  bind("rate", () => {
    db.speed = (db.speed + 1) % speeds.length;
    updateHud();
  });
  bind("pause", pause);
  updateHud();
}
const eventNames = new Map([
  ["heal", "생명 회복"], ["maxLife", "최대 생명 +1"], ["execute", "참살"],
  ["spare", "탄약 절약"], ["refill", "탄약 보충"], ["dodge", "회피"],
]);
function updateHud() {
  const buffs = [];
  for (const [id, end] of [[110, p.fury], [152, p.eliteUntil], [102, p.afterReload], [117, p.swift]]) {
    if (stat(id) && active(end))
      buffs.push(skills[id][0] + " " + Math.ceil(end - p.anim - 1e-8) + "초");
  }
  if (stat(103) && p.reloadKills) buffs.push("장전 +" + 5 * stat(103) * p.reloadKills + "%");
  if (stat(151) && p.eliteKills) buffs.push("살육 " + p.eliteKills + "/10");
  if (stat(147) && p.dodge) buffs.push("회피 +" + Math.round(p.dodge * 100) + "%p");
  $("buffs").textContent = buffs.join("  ·  ");
  const events = new Set<string>();
  for (const f of p.fx) {
    const label = eventNames.get(f.cue);
    if (label) events.add(label);
  }
  $("events").textContent = [...events].join("  ·  ");
  $("ammo").textContent =
    p.reload > 0
      ? "재장전  " +
        (p.reload / reloadSpeed()).toFixed(1) +
        "초  ·  0 / " +
        capacity()
      : "탄약　" + p.ammo + " / " + capacity();
  $("mag").style.color = p.reload > 0 || p.ammo <= 5 ? "#ffc457" : "#76ffe1";
  $("charge").style.width =
    100 *
      (p.reload > 0 ? 1 - p.reload / p.reloadDuration : p.ammo / capacity()) +
    "%";
  $("rate").textContent = speeds[db.speed] + "×";
  $("hp").textContent =
    (maxLife() > 10
      ? "♥ " + p.hp + "/" + maxLife()
      : "♥".repeat(p.hp) + "♡".repeat(Math.max(0, maxLife() - p.hp))) +
    (shielded()
      ? "　◈ 실드　"
      : stat(78)
        ? "　실드 " + Math.ceil(p.shieldWait / recovery()) + "초　"
        : "　") +
    "Lv." +
    p.lv;
  $("timer").textContent =
    clock(p.t) + " / " + clock(Math.min(9000, 720 * (p.stage + 1)));
  $("xp").style.width = (p.xp / need()) * 100 + "%";
  $("xpText").textContent = "XP  " + Math.floor(p.xp) + " / " + need();
  $("info").textContent =
    districts[p.stage % 4] +
    "　 /　" +
    weapons[p.gun] +
    "　 ·　 " +
    p.kills +
    " 처치　 ·　 " +
    p.gold +
    " G　 ·　 적 HP ×" +
    (healthScale(p.t) * config.hp).toFixed(2) +
    "　" +
    (db.god ? "무적" : "");
  const boss = p.foes.find((e) => e.kind);
  $("boss").innerHTML = boss
    ? '<div class="boss">' +
      ["", "정예 감염체", "변이체", "구역 지배자"][boss.kind] +
      '<div style="width:' +
      (boss.hp / boss.max) * 100 +
      '%"></div></div>'
    : "";
}
addEventListener("keydown", (e) => {
  if (e.code === "F5" || e.key === "F5" || ((e.ctrlKey || e.metaKey) && e.code === "KeyR")) {
    if (!checkpoint()) {
      e.preventDefault();
      if (mode === "play") pause();
    }
    return;
  }
  if (e.repeat) return;
  if (e.code === "Escape") {
    if (mode === "play" || mode === "cards") pause();
    else if (mode === "paused") proceed();
  } else if (mode === "cards" && /^[123]$/.test(e.key))
    $("card" + (+e.key - 1))?.click();
  else if (mode === "play") {
    e.preventDefault();
    held.add(e.code);
    if (e.code === "Space") $("rate").click();
  }
});
addEventListener("keyup", (e) => held.delete(e.code));
addEventListener("blur", () => {
  if (mode === "play") pause();
});
addEventListener("beforeunload", (e) => {
  if (!checkpoint()) {
    e.preventDefault();
    e.returnValue = true;
  }
});
addEventListener("pagehide", () => {
  if (["play", "paused", "cards", "boundary", "config"].includes(mode))
    checkpoint();
});
setInterval(() => {
  if (mode === "play") checkpoint();
}, 5000);
let prev = performance.now(),
  lastHud = 0;
function frame(now) {
  const dt = Math.min(0.15, (now - prev) / 1000);
  prev = now;
  if (mode === "play") {
    acc += dt * baseGameSpeed * speeds[db.speed];
    while (acc + 1e-10 >= 1 / 60 && mode === "play") {
      acc = Math.max(0, acc - 1 / 60);
      tick(1 / 60);
    }
    if (mode === "play" && now - lastHud > 100) {
      updateHud();
      lastHud = now;
    }
  }
  if (mode === "home") p.anim += dt;
  if (mode === "play" || mode === "home")
    render(
      p,
      mode === "home",
      dt,
      Math.min(config.maxZoom, 1.5 * (1 + config.camera * (rangeRatio() - 1))),
      rageRadius(),
    );
  requestAnimationFrame(frame);
}
boot();
requestAnimationFrame(frame);
