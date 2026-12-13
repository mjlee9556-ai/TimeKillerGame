@echo off
setlocal
chcp 65001 >nul
node --disable-warning=ExperimentalWarning -e "const fs=require('node:fs'); const code=fs.readFileSync(process.argv[1],'utf8').replace(/\r/g,'').split('\n// NODE START\n').pop(); new Function('require','process',code)(require,process)" "%~f0" %*
if errorlevel 1 pause
exit /b
// NODE START
'use strict';
const fs=require('node:fs'), path=require('node:path'), vm=require('node:vm');
const {stripTypeScriptTypes}=require('node:module');
const {createHash}=require('node:crypto');
const {spawn}=require('node:child_process');
const dir=path.dirname(process.argv[1]);
const root=dir;
const once=process.argv.includes('--once');
const out=path.join(root,'TimeKillerGame.html');
const marker='<!-- Afterglow local development build v1 -->';
if(!stripTypeScriptTypes) throw Error('Node.js 24 이상이 필요합니다.');
const read=file=>fs.readFileSync(path.join(root,'src',file),'utf8');
const digest=x=>createHash('sha256').update(x).digest('hex');
let previous='',written,opened=false,lastError='';
function build(){
  const [shell,game,view,save]=['shell.html','game.ts','view.ts','save.ts'].map(read);
  const hash=digest(JSON.stringify([shell,game,view,save]));
  if(previous===hash && fs.existsSync(out))return;
  if(shell.split('/*GAME*/').length!==2)throw Error('shell.html 삽입 위치 확인 필요');
  const strip=text=>stripTypeScriptTypes(text.replace(/^import .*$/gm,'').replace(/^export /gm,''));
  const imports=[game,view,save].flatMap(s=>s.match(/^import .*$/gm)||[]);
  if(imports.length!==3||!imports.every(s=>/from "(three|\.\/view|\.\/save)";\s*$/.test(s)))throw Error('모듈 구성이 변경되었습니다. 빌드 설정을 확인하세요.');
  const js=`(async function(){
const status=document.getElementById('notice');
status.textContent='Three.js 로딩 중…';
let T;
try { T=await import('https://cdn.jsdelivr.net/npm/three@0.160.0/build/three.module.js') }
catch(e){status.textContent='인터넷 연결을 확인하고 F5를 누르세요. Three.js 로딩 실패';return}
status.textContent='';
try{
const render=(()=>{${strip(view)}
return render;})();
const {encodeSave,decodeSave,maxSaveBytes}=(()=>{${strip(save)}
return {encodeSave,decodeSave,maxSaveBytes};})();
${strip(game)}
}catch(e){console.error(e);status.textContent='실행 오류 · '+e.message}
})();`;
  new vm.Script(js);
  const html=shell.replace('/*GAME*/',()=>js.replace(/<\/script/gi,'<\\/script'))+'\n'+marker;
  if(fs.existsSync(out)){
    const old=fs.readFileSync(out,'utf8');
    if(!old.endsWith(marker)||(written&&digest(old)!==written))throw Error('기존 TimeKillerGame.html 파일이 있어 보호했습니다. 원본을 다른 이름으로 보관한 뒤 다시 실행하세요.');
    if(old===html){previous=hash;written=digest(html);return}
  }
  const tmp=out+'.'+process.pid+'.tmp';
  fs.writeFileSync(tmp,html,{flag:'wx'});
  try{fs.renameSync(tmp,out)}finally{if(fs.existsSync(tmp))fs.unlinkSync(tmp)}
  written=digest(html);previous=hash;
  console.log(new Date().toLocaleTimeString(),'갱신 완료 · 브라우저에서 F5로 적용');
}
function update(){
  try{
    build();
    lastError='';
    if(!opened&&!once){
      opened=true;
      spawn('explorer.exe',[out],{stdio:'ignore',detached:true}).unref();
      console.log('자동 갱신 중 · 이 창을 열어 두세요. 종료는 Ctrl+C');
    }
  }catch(e){
    if(once||!opened)throw e;
    if(lastError!==e.message)console.error('갱신 보류 · 마지막 정상 파일 유지', e.message);
    lastError=e.message;
  }
}
console.log('실행 파일',out);
update();
if(!once)setInterval(update,900);
