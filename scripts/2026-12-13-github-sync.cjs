"use strict";
const fs = require("node:fs");
const path = require("node:path");
const {createHash} = require("node:crypto");
const {execFileSync} = require("node:child_process");
const root = path.resolve(__dirname, "..");
process.chdir(root);
const target = "https://github.com/mjlee9556-ai/TimeKillerGame.git";
const ref = "refs/heads/master";
const git = (...args) => execFileSync("git",args,{
  cwd:root,encoding:"utf8",stdio:["inherit","pipe","inherit"]
}).trimEnd();
const ensure = (ok, reason) => { if(!ok) throw Error(reason); };
const log = message => console.log(new Date().toLocaleTimeString(),message);
const allowed = new Set([
  ".gitignore","HANDOFF.md","README.md","package.json","package-lock.json",
  "src/game.ts","src/view.ts","src/save.ts","src/shell.html","scripts/build.cjs",
  "docs/skill-audit.md","tests/check.cjs","tests/effects.js","tests/test.cjs","tests/storage.cjs",
  "2026-12-13-Afterglow-Connect.cmd","2026-12-13-Afterglow-Sync.cmd",
  "2026-12-13-Afterglow-GitHub.cmd","scripts/2026-12-13-github-sync.cjs",
  "tests/2026-12-13-mixed.cjs","tests/2026-12-13-reload.cjs","tests/2026-12-13-performance.cjs",
  "docs/2026-12-13-HANDOFF.md","docs/2026-12-13-skill-visuals.md",
]);
const split = output => output.split("\0").filter(Boolean).sort();
function guard() {
  ensure(git("symbolic-ref","HEAD") === ref, "master 브랜치에서만 실행하세요.");
  for(const args of [[],["--push"]])
    ensure(git("remote","get-url","--all",...args,"origin") === target, "원격 저장소 주소를 확인하세요.");
  ensure(!git("diff","--cached","--name-only","-z"), "이미 스테이징된 작업이 있어 중지합니다.");
  for(const entry of ["MERGE_HEAD","CHERRY_PICK_HEAD","REVERT_HEAD","rebase-merge","rebase-apply"])
    ensure(!fs.existsSync(git("rev-parse","--git-path",entry)), "진행 중인 Git 작업이 있습니다.");
}
function snapshot() {
  const files=split(git("diff","--no-renames","--name-only","-z","HEAD"))
    .concat(split(git("ls-files","--others","--exclude-standard","-z"))).sort();
  const hash=createHash("sha256").update(git("rev-parse","HEAD"));
  for(const name of files){
    ensure(allowed.has(name),"목록 밖 변경을 확인하세요: "+name);
    ensure(fs.existsSync(name) && fs.lstatSync(name).isFile(),"삭제 또는 링크 변경을 확인하세요: "+name);
    hash.update(name).update("\0").update(fs.readFileSync(name)).update("\0");
  }
  return {files, digest:hash.digest("hex")};
}
function verify() {
  log("전체 테스트 및 빌드 검사 중");
  execFileSync("cmd.exe",["/d","/c","npm.cmd run verify"],{stdio:"inherit"});
}
function refreshHTML() {
  execFileSync("cmd.exe",["/d","/c","2026-12-13-Afterglow-Sync.cmd --once"],{stdio:"inherit"});
}
function sync(before) {
  guard();
  git("fetch","origin");
  const local=git("rev-parse","HEAD"), remote=git("rev-parse","origin/master");
  ensure(snapshot().digest===before.digest,"검사 시작 전 변경 발생. 다시 실행하세요.");
  if(local!==remote) {
    ensure(!before.files.length && !git("status","--porcelain"),
      "원격과 로컬에 모두 변경이 있습니다. 자동 병합하지 않습니다.");
    ensure(git("merge-base",local,remote)===local,
      "로컬 전용 커밋이 있거나 이력이 갈라졌습니다. GitHub Desktop에서 검토하세요.");
    const incoming=split(git("diff","--no-renames","--name-only","-z",local,remote));
    ensure(incoming.every(name=>allowed.has(name)),"허용 목록 밖 원격 변경이 있어 중지합니다.");
    git("merge","--ff-only",remote);
    log("원격 변경을 반영했습니다. 변경 내용을 확인한 후 다시 실행하세요.");
    return false;
  }
  if(!before.files.length) {
    log("[OK] master = origin/master "+local.slice(0,10));
    return true;
  }
  console.log(before.files.join("\n"));
  verify();
  refreshHTML();
  guard();
  if(snapshot().digest!==before.digest) {
    log("검사 중 수정됨. 다음 검사까지 전송 보류");
    return true;
  }
  git("add","--",...before.files);
  ensure(JSON.stringify(split(git("diff","--cached","--name-only","-z")))===JSON.stringify(before.files),
    "스테이징 목록이 변경되었습니다. 검토하세요.");
  git("diff","--cached","--check");
  ensure(snapshot().digest===before.digest && !git("diff","--name-only"),
    "스테이징 중 파일 변경이 감지되었습니다.");
  git("commit","-m","Afterglow: 검증된 게임 변경 동기화");
  const head=git("rev-parse","HEAD");
  ensure(git("rev-parse","HEAD^")===local,"커밋 이력이 변경되었습니다.");
  ensure(JSON.stringify(split(git("diff","--no-renames","--name-only","-z",local,head)))===JSON.stringify(before.files),
    "커밋 파일 목록을 확인하세요.");
  guard();
  git("push","origin",head+":"+ref);
  ensure(git("ls-remote","origin",ref).split(/\s/)[0]===head,"GitHub 반영 확인 실패");
  log("[OK] GitHub master "+head.slice(0,10));
  return true;
}
async function main() {
  guard();
  let previous="",changedAt=0,lastSync=0;
  const once=process.argv.includes("--once");
  for(;;) {
    const state=snapshot();
    if(state.digest!==previous) {
      previous=state.digest;
      changedAt=Date.now();
      if(state.files.length) log(state.files.length+"개 파일 변경 감지");
    }
    if(once || (state.files.length ? Date.now()-changedAt>=30000 : Date.now()-lastSync>=60000)) {
      if(!sync(state) || once) break;
      lastSync=Date.now();
    }
    await new Promise(resolve=>setTimeout(resolve,5000));
  }
}
main().catch(error=>{
  console.error("[STOP]",error.message);
  console.error("작업을 보존했습니다. GitHub Desktop에서 상태를 확인하세요.");
  process.exitCode=1;
});
