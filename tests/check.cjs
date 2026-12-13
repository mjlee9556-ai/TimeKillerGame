const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");
const fs = require("node:fs");
const path = require("node:path");
const results = path.resolve(__dirname, "../test-results");
require("node:fs").mkdirSync(results, { recursive: true });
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
      .getByText("저장 공간 부족 또는 접근 제한으로 기존 기록을 유지했습니다.")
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
