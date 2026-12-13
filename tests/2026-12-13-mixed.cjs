// Isolated Chromium profile. Start just before the first boss and play through the next zone.
const {chromium} = require("playwright-core");
const {pathToFileURL} = require("node:url");
const path = require("node:path");
const assert = require("node:assert/strict");
(async()=>{
  const browser = await chromium.launch({channel:process.env.BROWSER_CHANNEL || "chrome",args:["--enable-unsafe-swiftshader"]});
  try {
    const page = await browser.newPage({viewport:{width:960,height:600}});
    const cdp = await page.context().newCDPSession(page);
    const errors = [];
    page.on("pageerror",e=>errors.push(e.message));
    await page.goto(pathToFileURL(path.resolve(__dirname,"../dist/Afterglow.html")).href);
    await page.click("#start");
    await page.evaluate(()=>{
      const key="afterglow.pc.v1", data=JSON.parse(localStorage.getItem(key)), r=data.run;
      data.speed=8;
      data.god=true;
      const types=["human","frog","centipede","bird","turtle","beast","gargoyle"];
      Object.assign(r,{t:719,anim:719,eliteAt:720,lv:22,queue:[],cards:[],id:121,
        stats:{0:1,11:1,13:1,91:1,93:1,94:1,95:1,105:1,106:1,125:1,126:1,128:1,130:1,135:1,136:1,137:1,145:1,146:1,150:1,152:1},
        foes:Array.from({length:121},(_,i)=>({
          type:i===120?"human":types[i%types.length],kind:i===120?1:0,id:i+1,
          x:Math.sin(i*2.4)*(12+i%7),z:Math.cos(i*2.4)*(12+i%7),hp:100,max:100,freeze:0,slow:0
        }))});
      localStorage.setItem(key,JSON.stringify(data));
    });
    await page.reload();
    await page.click("#resume");
    await page.evaluate(()=>{
      window.samples=[];
      let last=performance.now();
      function frame(now){
        if(now>last) window.samples.push(now-last);
        last=now;
        (document.querySelector("#card0") || document.querySelector("#next"))?.click();
        requestAnimationFrame(frame);
      }
      requestAnimationFrame(frame);
    });
    let last;
    for(let i=1;i<=12;i++){
      await page.waitForTimeout(15000);
      const result=await page.evaluate(()=>{
        const s=window.samples.splice(0).sort((a,b)=>a-b);
        const r=JSON.parse(localStorage.getItem("afterglow.pc.v1")).run;
        return {time:Math.round(r.anim),stage:r.stage,boss:r.boss,foes:r.foes.length,kills:r.kills,
          fps:Math.round(1000*s.length/s.reduce((a,b)=>a+b,0)),p95:Math.round(s[Math.floor(s.length*.95)]),
          stalls:s.filter(ms=>ms>100).length,rate:document.querySelector("#rate")?.textContent};
      });
      await cdp.send("HeapProfiler.collectGarbage");
      const heap=await cdp.send("Runtime.getHeapUsage");
      console.log(i,JSON.stringify({...result,heapMiB:+(heap.usedSize/1048576).toFixed(1)}));
      assert.ok(!last || result.time>last.time,"autosave did not advance");
      last=result;
      assert.deepEqual(errors,[]);
    }
    assert.ok(last.stage>=1 && last.boss>=1);
    console.log("PASS mixed encounter, boss and autosave");
  } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
