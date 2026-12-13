const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const results = path.resolve(__dirname, "../test-results");
require("node:fs").mkdirSync(results, { recursive: true });
async function checkEffects(browser, url, data, combined = false) {
  const page = await browser.newPage({ viewport: { width: 960, height: 600 } });
  try {
    // Isolate a fifth shot and advance the actual build one frame at a time.
    const sample = structuredClone(data);
    sample.speed = 0;
    sample.settings.damage = 1;
    sample.god = false;
    Object.assign(sample.run, {
      x: 0, z: 0, gun: 0, shot: 0, ammo: 30, reload: 0, spawn: 10,
      side: 10, drone: 10, fx: [], gems: [], queue: [], cards: [],
      stats: {135: 1, 136: 1}, meteorShots: 4,
      foes: [{type: "turtle", kind: 0, id: 1, x: 5, z: 2,
        hp: 125, max: 125, freeze: 1, slow: 0}],
    });
    if (combined) {
      const r = sample.run;
      Object.assign(r, {
        stats: {7:1, 78:1, 110:1, 112:1, 120:1, 145:1, 146:1, 150:1, 152:1},
        anim: 2, fury: 17, eliteUntil: 32, heatAt: 2.01, healAt: 2.01,
        shot: 10, hp: 3, shieldWait: 0, windAt: 2.01,
        foes: [
          {...r.foes[0], x: 7, z: 3, burn: 5, flames: [5], shocked: true, curse: 4},
          {...r.foes[0], id: 2, x: -8, z: -4, freeze: 0, shocked: true},
          {...r.foes[0], id: 3, x: 3, z: -2, freeze: 0},
        ],
      });
    }
    await page.addInitScript(profile => {
      localStorage.setItem("afterglow.pc.v1", JSON.stringify(profile));
      let now = 0;
      performance.now = () => now;
      window.requestAnimationFrame = cb => {
        window.advance = ms => cb(now += ms);
        return 1;
      };
    }, sample);
    await page.goto(url);
    await page.evaluate(() => document.querySelector("#resume").click());
    if (combined) {
      await page.evaluate(() => window.advance(150));
      assert.match(await page.textContent("#buffs"), /격분 15초.*강강약약 30초/);
      assert.equal(await page.textContent("#events"), "생명 회복");
      const colors = await page.evaluate(() => {
        const c = document.querySelectorAll("canvas")[1].getContext("2d");
        const pixels = c.getImageData(620, 290, 72, 42).data;
        const set = new Set();
        for (let i = 0; i < pixels.length; i += 4)
          set.add((pixels[i] << 16) + (pixels[i+1] << 8) + pixels[i+2]);
        return [...set];
      });
      for (const color of [0x77edff, 0xff8935, 0xee89ff, 0xfff057])
        assert.ok(colors.includes(color), "missing status " + color.toString(16));
      await page.screenshot({path: path.join(results, "2026-12-13-skill-effects.png")});
      await page.evaluate(() => {for (let i = 0; i < 4; i++) window.advance(125)});
      assert.equal(await page.textContent("#events"), "");
      assert.equal(await page.textContent("#rate"), "1×");
      const elapsed = await page.evaluate(() => {
        const read = () => JSON.parse(localStorage.getItem("afterglow.pc.v1")).run.t;
        document.querySelector("#pause").click();
        const start = read();
        window.advance(2000);
        document.querySelector("#resume").click();
        for (let i = 0; i < 20; i++) window.advance(100);
        document.querySelector("#pause").click();
        return read() - start;
      });
      assert.ok(Math.abs(elapsed - 2.2) < 1e-7, "1× clock drift: " + elapsed);
      console.log("PASS combined status icons and timed HUD");
      return;
    }
    for (const [phase, ms] of [["fall", 150], ["impact", 245]]) {
      const orange = await page.evaluate(delta => {
        while (delta > 0) {
          window.advance(Math.min(delta, 125));
          delta -= 125;
        }
        const overlay = document.querySelectorAll("canvas")[1];
        const pixels = overlay.getContext("2d").getImageData(0, 0, 960, 600).data;
        let count = 0;
        for (let i = 0; i < pixels.length; i += 4)
          if (pixels[i] > 220 && pixels[i + 1] < 210 &&
              pixels[i + 2] < 110 && pixels[i + 3] > 100) count++;
        return count;
      }, ms);
      await page.screenshot({path: path.join(results, "2026-12-13-meteor-" + phase + ".png")});
      assert.ok(orange > 200, phase + " missing meteor pixels: " + orange);
    }
    console.log("PASS meteor fall and impact");
  } finally {
    await page.close();
  }
}
(async () => {
  const b = await chromium.launch({
    channel: process.env.BROWSER_CHANNEL || "chrome",
    args: ["--enable-unsafe-swiftshader"],
  });
  try {
    const page = await b.newPage({ viewport: { width: 1050, height: 660 } });
    page.setDefaultTimeout(8000);
    const errors = [];
    page.on("pageerror", (e) => errors.push(e));
    await page.goto(
      require("url").pathToFileURL(
        path.resolve(__dirname, "../dist/Afterglow.html"),
      ).href,
    );
    const click = (id) => page.click("#" + id);
    await page.waitForTimeout(600);
    await page.screenshot({ path: path.join(results, "home.png") });
    await click("codex");
    const count = await page.locator("details p").count();
    if (count !== 64) throw Error("skill count: " + count);
    await click("back");
    await click("dev");
    const balance = () => page.locator("#balance strong").allTextContents();
    await page.fill("#grant-gold", "123456");
    await page.fill("#grant-parts", "-1");
    await click("grant");
    if ((await balance()).join() !== "0,0,0") throw Error("invalid grant");
    await page.fill("#grant-parts", "50");
    await page.fill("#grant-stone", "99");
    await click("grant");
    await page.reload();
    await click("dev");
    if ((await balance()).join() !== "123456,50,99") throw Error("grant save");
    await click("god");
    await page.fill("#setdamage", "50");
    await click("back");
    await click("start");
    const labels = await page.locator(".card small").allTextContents();
    if (
      labels.length !== 3 ||
      labels.some((v, i) => !v.startsWith(i + 1 + " - ") || !v.includes("계열"))
    )
      throw Error("card labels " + labels);
    await page.screenshot({ path: path.join(results, "cards.png") });
    await click("card0");
    await page.keyboard.down("KeyD");
    await page.waitForTimeout(1200);
    await page.keyboard.up("KeyD");
    await page.screenshot({ path: path.join(results, "game.png") });
    await click("pause");
    const download = page.waitForEvent("download");
    await click("exportSave");
    const save = await download;
    assert.match(save.suggestedFilename(), /\.save\.json$/);
    const buffer = await fs.promises.readFile(await save.path());
    const payload = JSON.parse(buffer.toString("utf8"));
    assert.ok(payload.data.run.t > 0);
    assert.equal(payload.data.gold, 123456);
    await checkEffects(b, page.url(), payload.data);
    await checkEffects(b, page.url(), payload.data, true);
    // A separate context has no shared cookies, profile or game storage.
    const other = await b.newPage();
    other.setDefaultTimeout(8000);
    other.on("pageerror", (e) => errors.push(e));
    await other.goto(page.url());
    await other.click("#dev");
    await other.fill("#grant-gold", "17");
    await other.click("#grant");
    await other.click("#back");
    const read = () =>
      other.evaluate(() => localStorage.getItem("afterglow.pc.v1"));
    const before = await read();
    const upload = async (bytes) => {
      const chooser = other.waitForEvent("filechooser");
      await other.click("#importSave");
      await (
        await chooser
      ).setFiles({
        name: "transfer.save.json",
        mimeType: "application/json",
        buffer: bytes,
      });
    };
    await upload(Buffer.from("{"));
    await other.getByText("JSON 파일을 읽을 수 없습니다.").waitFor();
    assert.equal(await read(), before);
    const cancelled = other
      .waitForEvent("dialog")
      .then((dialog) => dialog.dismiss());
    await upload(buffer);
    await cancelled;
    assert.equal(await read(), before);
    await other.evaluate(() => {
      Storage.prototype.setItem = () => {
        throw new DOMException("Full", "QuotaExceededError");
      };
    });
    other.once("dialog", (dialog) => dialog.accept());
    await upload(buffer);
    await other
      .getByText("저장 실패 · 저장 공간과 접근 권한을 확인하고 다시 시도하세요.")
      .waitFor();
    assert.equal(await read(), before);
    await other.reload();
    other.once("dialog", (dialog) => dialog.accept());
    await upload(buffer);
    await other.waitForSelector("#resume");
    assert.deepEqual(JSON.parse(await read()), payload.data);
    await other.reload();
    await other.click("#resume");
    await other.click("#pause");
    const resumed = JSON.parse(await read());
    assert.ok(resumed.run.t >= payload.data.run.t);
    assert.equal(resumed.gold, payload.data.gold);
    assert.deepEqual(resumed.run.stats, payload.data.run.stats);
    await other.close();
    console.log(
      "PASS save download, invalid import, cancel, transfer and resume",
    );
    await click("save");
    await page.reload();
    await click("resume");
    await click("pause");
    await click("dev");
    await page.fill("#grant-stone", "1");
    await click("grant");
    if ((await balance()).join() !== "123456,50,100")
      throw Error("paused grant");
    await click("warp");
    await click("resume");
    for (let i = 0; i < 60; i++) {
      if (await page.locator("#next").count()) break;
      if (await page.locator("#card0").count()) await click("card0");
      await page.waitForTimeout(300);
    }
    console.log(await page.locator("body").innerText());
    await click("infinite");
    await click("pause");
    await click("finish");
    console.log(await page.locator("body").innerText());
    await click("shop");
    await click("upgrade");
    await click("back");
    await click("start");
    if (errors.length) throw errors[0];
  } finally {
    await b.close();
  }
})();
