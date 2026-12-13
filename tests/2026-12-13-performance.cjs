// Run after npm run build with node --expose-gc tests/2026-12-13-performance.cjs
const fs = require("node:fs");
const path = require("node:path");
const { stripTypeScriptTypes } = require("node:module");
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const root = path.resolve(__dirname, "..");
const baseline = process.argv.includes("--baseline");
const archive = path.join(root, "2026-12-13-Afterglow-backup-performance", "2026-12-13-before.zip");
function read(name) {
  return baseline && name === "game.ts" ? require("node:child_process").execFileSync("tar.exe", ["-xOf",archive,"src/"+name], {encoding:"utf8"})
    : fs.readFileSync(path.join(root, "src", name),"utf8");
}
const source = ["save.ts", "game.ts"].map(name =>
  read(name)
    .replace(/^import .*$/gm, "").replace(/^export /gm, "")
).join("\n");

function scenario() {
  let seed = 123;
  Math.random = () => ((seed = (Math.imul(1664525, seed) + 1013904223) >>> 0) / 4294967296);
  db.god = true;
  Object.assign(config, { hp: 50, damage: 0.1, enemySpeed: 0.1, density: 3 });
  p = fresh();
  Object.assign(p, {
    gun: 0, queue: [], t: 5400, eliteAt: 6200, spawn: 800, lv: 50, id: 480,
    stats: { 0:1, 13:1, 105:1, 106:1, 120:1, 130:1, 135:1, 136:1, 146:1 },
    foes: Array.from({length:480}, (_,i) => ({
      id:i+1, type:"turtle", kind:0, hp:125, max:125, slow:0,
      x:(i % 30 - 14.5)*1.35, z:(Math.floor(i / 30)-7.5)*1.35,
      freeze:i%3 ? 0 : 700, shocked:true, burn:700, flames:[700],
    })),
  });
  const profile = JSON.parse(JSON.stringify({...db,run:p}));
  encodeSave(profile,saveModel());
  const step = n => {
    for(let i=0;i<n;i++) tick(1/60);
    assert.equal(p.foes.length,480);
    assert.equal(p.queue.length,0);
    return [p.shots,p.fx.length];
  };
  return {profile, step};
}
const noop = () => {};
const game = new Function("Math","assert","document","localStorage","addEventListener","requestAnimationFrame","setInterval",
  stripTypeScriptTypes(source)+"\nreturn ("+scenario+")()")(
    Object.create(Math),assert,{getElementById:()=>({style:{}})}, {getItem:()=>null,setItem:noop}, noop,noop,noop);
async function browserTest() {
  const browser = await chromium.launch({channel:process.env.BROWSER_CHANNEL || "chrome",
    args:["--enable-unsafe-swiftshader"]});
  try {
    for(const speed of [0,8]) {
      const page = await browser.newPage({viewport:{width:960,height:600}});
      const errors = [];
      page.on("pageerror", e=>errors.push(e));
      await page.addInitScript(data=>localStorage.setItem("afterglow.pc.v1",JSON.stringify(data)),
        {...game.profile,speed});
      await page.goto(require("node:url").pathToFileURL(path.join(root,"dist/Afterglow.html")).href);
      await page.evaluate(()=>document.querySelector("#resume").click());
      await page.waitForTimeout(650);
      const result = await page.evaluate(async()=>{
        const start = performance.now();
        let frames = 0;
        while(performance.now()-start < 3000) {
          await new Promise(resolve=>requestAnimationFrame(resolve));
          frames++;
        }
        return {fps:+(frames*1000/(performance.now()-start)).toFixed(1), rate:document.querySelector("#rate").textContent};
      });
      console.log("Chrome", result);
      assert.equal(result.rate,speed ? "3×":"1×");
      assert.deepEqual(errors,[]);
      if(speed===8) await page.screenshot({path:path.join(root,"test-results","2026-12-13-crowd.png")});
      await page.close();
    }
  } finally { await browser.close(); }
}
(async()=>{
  if(baseline) assert.ok(process.argv.includes("--node-only"));
  if(!process.argv.includes("--node-only")) await browserTest();
  if(process.argv.includes("--browser-only")) return;
  assert.ok(global.gc,"use --expose-gc");
  for(let minute=1;minute<=10;minute++){
    const start=performance.now();
    const [shots,fx]=game.step(3600);
    const ms=performance.now()-start;
    global.gc();
    console.log({minute,ms:Math.round(ms),heapMiB:+(process.memoryUsage().heapUsed/1048576).toFixed(2),shots,fx});
  }
})().catch(e=>{console.error(e);process.exitCode=1});
