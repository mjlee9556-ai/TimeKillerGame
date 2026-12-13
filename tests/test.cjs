const assert = require("node:assert/strict");
const fs = require("fs");
const path = require("node:path");
const nodes = {};
const document = { getElementById: (id) => (nodes[id] ??= { style: {} }) };
const store = new Map();
const localStorage = { getItem(k) {return store.get(k) ?? null}, setItem(k,v) {store.set(k,v)} };
function addEventListener() {}
function setInterval() {}
function requestAnimationFrame() {}
const code =
  fs
    .readFileSync(path.join(__dirname, "../src/save.ts"), "utf8")
    .replace(/^export /gm, "") +
  "\n" +
  fs
    .readFileSync(path.join(__dirname, "../src/game.ts"), "utf8")
    .replace(/^import .*$/gm, "");
eval(
  (require("node:module").stripTypeScriptTypes?.(code) ?? require("esbuild").transformSync(code, { loader: "ts" }).code) +
    `
nodes.start.onclick()
assert.equal(Object.keys(skills).length,64)
assert.equal(trees.flatMap(t=>t.ids).length,64)
assert.equal(new Set([...trees.flatMap(t=>t.ids)]).size,64)
assert.equal(healthScale(720),1.9)
assert.equal(healthScale(3600),8.5)
const initial=p
const schema=saveModel()
const transfer=data=>decodeSave(encodeSave(data,schema),schema).data
assert.deepEqual(transfer(db),JSON.parse(JSON.stringify(db)))
const noRun={...db,run:null}
assert.deepEqual(transfer(noRun),noRun)
const waiting=structuredClone(db)
Object.assign(waiting.run,{queue:[],cards:[],ammo:0,reload:0.75,reloadDuration:1.5,shieldWait:63,stats:{78:1},items:[[0,3]],gems:[{x:1,z:2,type:0,value:1}]})
assert.deepEqual(transfer(waiting),waiting)
for(const corrupt of [
 x=>x.version++,x=>x.data.gold=-1,x=>x.data.settings.damage="20",
 x=>x.data.levels.pop(),x=>x.data.run.queue=["<div>"],
 x=>x.data.run.ammo=999,x=>x.data.run.foes[0].type="unknown",
 x=>x.data.run.stats[999]=1,x=>x.data.run.items=[[0,10]],
 x=>x.data.run.hp=0,x=>x.data.run.cards=[999]
]){
 const file=JSON.parse(encodeSave(db,schema))
 corrupt(file)
 assert.throws(()=>decodeSave(JSON.stringify(file),schema))
}
${fs.readFileSync(path.join(__dirname, "effects.js"), "utf8")}
for(let gun=0;gun<12;gun++){
 p=fresh();p.gun=gun;p.stats={90:1};p.side=p.drone=1000
 spawn()
 const target=Object.assign(p.foes[0],{hp:1e7,max:1e7,x:5,z:0,d:5,a:Math.PI/2})
 for(let i=0;i<30;i++){
   p.shot=0;shoot(1/60,[target])
   assert.equal(p.ammo,29-i)
 }
 assert.equal(p.reload,1.5)
 assert.equal(p.shots,30)
 if([0,1,2,8].includes(gun))assert.equal(p.fx.filter(f=>f.style===['bullet','pellet','arrow'][gun]||gun===8&&f.style==='bullet').length,gun===1?210:30)
 p.shot=0
 for(let i=0;i<89;i++)shoot(1/60,[target])
 assert.equal(p.shots,30)
 assert.equal(p.fx.filter(f=>f.kind==='smite').length,0)
 p=JSON.parse(JSON.stringify(p))
 p.x=2
 p.foes=[10,11,11.01].map(x=>({x,z:0,hp:100}))
 shoot(1/60,[])
 assert.equal(p.ammo,30)
 assert.equal(p.reloads,1)
 assert.deepEqual(p.foes.map(e=>e.hp),[91,91,100])
 shoot(1/60,[])
 assert.equal(p.fx.filter(f=>f.kind==='smite').length,2)
}
p=fresh();p.gun=0;p.stats={100:1,101:1};p.side=p.drone=100
spawn()
Object.assign(p.foes[0],{hp:10000,x:2,z:0})
for(let i=0;i<30;i++){p.shot=0;shoot(1/60,p.foes)}
assert.equal(p.foes[0].hp,9100)
assert.equal(capacity(),32);assert.equal(reloadSpeed(),1.3)
p=fresh();p.gun=0
spawn(1,12)
enemyStrike(10);assert.ok(p.strike)
p.x=4
enemyStrike(1.6);assert.equal(p.hp,5)
enemyStrike(4);enemyStrike(1.59);assert.equal(p.hp,5)
enemyStrike(.01);assert.equal(p.hp,4)
takeHit();assert.equal(p.hp,4)
p.inv=0;p.stats={78:1};takeHit();assert.equal(p.hp,4);assert.ok(!shielded())
updateShield(89.99);assert.ok(!shielded());updateShield(.01);assert.ok(shielded())
p.x=0;p.stats={78:1,79:1,80:1,81:1,82:1}
p.foes=[{x:2,z:0,hp:1000,freeze:0},{x:7,z:0,hp:1000,freeze:0}]
assert.equal(blessing(),1.25)
for(let i=0;i<1200;i++)updateShield(1/60)
assert.equal(p.foes[0].hp,691)
assert.equal(p.foes[1].hp,1000)
assert.equal(p.foes[0].freeze,2)
p.inv=0;takeHit()
assert.equal(p.foes[0].hp,682)
assert.equal(blessing(),1)
updateShield(44.99);assert.ok(!shielded())
updateShield(.01);assert.ok(shielded())
p=fresh();p.gun=0;p.stats={91:1,92:1}
p.foes=[1,2,3,4].map(x=>({x,z:0,hp:100}))
fragments({x:0,z:0,id:1})
assert.deepEqual(p.foes.map(e=>e.hp),[95.95,95.95,95.95,100])
assert.equal(family(92),"대미지 계열")
assert.equal(family(80),"실드 계열")
p=fresh()
p.gun=0
p.stats[0]=1
p.shot=p.drone=p.side=100
const radius=rageRadius()
for(const x of [radius-.01,radius,radius+.01]){
 spawn()
 Object.assign(p.foes.at(-1),{x,z:0,hp:100,max:100})
}
for(let i=0;i<179;i++)shoot(1/60,[])
assert.deepEqual(p.foes.map(e=>e.hp),[100,100,100])
shoot(1/60,[])
assert.deepEqual(p.foes.map(e=>e.hp),[94,94,100])
assert.equal(p.fx.filter(f=>f.kind==="rage").length,2)
p.stats={125:1}
for(let i=1;i<=2;i++){
 p.shots=i
 shotEffects(p.foes[0],p.foes,30,30)
 assert.equal(p.foes[0].hp,i===2?85:94)
}
assert.equal(p.fx.filter(f=>f.kind==="bolt").length,3)
for(const type of ["centipede","frog","gargoyle"]){
 assert.ok(enemyBase(0,type)>Math.max(species.human.hp,species.bird.hp))
}
assert.ok(species.frog.speed<species.human.speed)
p.lv=5;assert.equal(densityFactor(),.75)
p.lv=6;assert.equal(densityFactor(),1)
for(let run=0;run<50;run++){
 p=fresh()
 for(let count=0;count<64;count++){
   const pool=candidates('레벨 업')
   const last=p.cards
   p.cards=drawCards(pool,last)
   assert.equal(p.cards.length,Math.min(3,pool.length))
   assert.equal(new Set(p.cards).size,p.cards.length)
   assert.ok(p.cards.every(i=>!stat(i)))
   assert.equal(p.cards.filter(i=>!last.includes(i)).length,Math.min(3,pool.filter(i=>!last.includes(i)).length))
   p.stats[pick(p.cards)]=1
 }
 assert.equal(candidates('각성 결정').length,0)
 assert.equal(candidates('정예 특성').length,0)
 assert.equal(candidates("보스 특성").length,0)
 p.queue=['레벨 업']
 proceed()
 assert.equal(p.reserved,1)
 p.stage=1
 assert.equal(candidates('레벨 업').length,64)
 tick(1/60)
 assert.equal(p.queue[0],'예약 강화')
 assert.equal(p.cards.length,3)
}
for(const tree of trees){
 p=fresh()
 p.gun=0
 p.queue=[]
 for(const id of [...tree.ids])p.stats[id]=1
 p.hp=2
 p.kills=10
 for(let i=0;i<12;i++){
   spawn(0,2+i*.3)
   p.foes[i].hp=p.foes[i].max=1000000
 }
 config.hp=5000
 db.god=true
 for(let i=0;i<1900;i++)tick(1/60)
 assert.ok(p.shots>20)
 assert.ok(p.foes.every(e=>Number.isFinite(e.hp)))
 assert.ok(p.hp>=2)
}
config.hp=1
p=initial
assert.equal(p.foes.length,12)
assert.ok(p.foes.every(e=>["human","beast"].includes(e.type)))
assert.equal(spawnRate(),1.5)
for(const [name,start,share] of arrivals){
  for(const [offset,scale] of [[-1,0],[60,.5],[120,1]]){
    let count=0
    for(let i=0;i<12000;i++)if(randomType(start+offset,(i+.5)/12000)===name)count++
    assert.equal(count,Math.round(12000*share*scale))
  }
}
for(const t of [60,360,720,1440,2000]){
 p.t=t
 assert.equal(spawnRate(),.75*({60:3,360:8,720:14,1440:20,2000:20})[t])
}
p.t=0
assert.equal(new Set(p.cards).size,3)
assert.deepEqual(speeds,[1,1.25,1.5,1.75,2,2.25,2.5,2.75,3])
assert.ok(!available(11))
p.cards=[0,8,7]
choose()
nodes.card0.onclick()
assert.ok(available(11)&&available(12)&&!available(13))
assert.equal(rangeRatio(),1.15)
for(let i=0;i<10;i++)p.gems.push({x:0,z:0,type:0,value:1})
tick(1/60)
assert.equal(p.lv,2)
assert.equal(need(),15)
nodes.card0.onclick()
db.god=true
let stops=[]
for(let k=1;k<=12;k++){
 p.t=k*720-.01;p.eliteAt=k*720
 tick(1/60)
 p.foes.find(e=>e.kind===3).hp=-1
 tick(1/60)
 while(mode==='cards')nodes.card0.onclick()
 if(mode==='boundary'){
 assert.equal(transfer(db).run.choice,true)
 stops.push(k*12)
 if(k===1)nodes.infinite.onclick()
 else nodes.next.onclick()
 }
 assert.equal(p.stage,k)
}
assert.deepEqual(stops,[12,36,60,84,108,132])
assert.equal(growth(),1.01**12)
p.t=8999.995
tick(1/60)
assert.equal(mode,'result')
assert.equal(p.items.length,38)
assert.equal(db.run,null)
const gold=db.gold
finish('test')
assert.equal(db.gold,gold)
console.log('PASS',stops,gold)
`,
);
