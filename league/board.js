"use strict";
const el = id => document.getElementById(id);
let key = sessionStorage.getItem("pbx-key") || "";
let records = [], loaded = false, sequence = 0, earlier = false;
const modes = {PRACTICE:"Practice",BEGINNER:"Beginner",EXPERT:"Expert",INSANE:"Insane",KIDS:"Kids"};
const devices = {mouse:"Mouse",gamepad:"Gamepad",lightgun:"Light gun",keyboard:"Keyboard"};
const old = r => !r.device || r.device === "legacy";
function chooseCategory() {
  const rows = records.filter(r=> earlier ? old(r) : r.device===el("device").value);
  const first = rows.find(r=>!r.stage) || rows[0];
  if(first) {
    el("mode").value=first.mode;
    el("players").value=first.players;
    el("rules").value=first.continues?"1":"0";
  }
  el("stage").replaceChildren();
  draw(true);
}
function options(id, pairs) {
  const box = el(id), prev = box.value;
  box.replaceChildren(...pairs.map(([value, name]) => new Option(name, value)));
  if (pairs.some(([value]) => value === prev)) box.value = prev;
}
function draw(autoStage=false) {
  el("earlier").hidden=!records.some(old);
  el("earlier").textContent=earlier?"Back to scores":"Earlier scores";
  el("boardTitle").textContent=earlier?"Earlier scores":"Personal bests";
  el("device").parentElement.hidden=earlier;
  const set = records.filter(r => (earlier?old(r):r.device===el("device").value) &&
    r.mode === el("mode").value && r.players === +el("players").value &&
    (r.continues > 0) === (el("rules").value === "1"));
  const stages = [...new Set(set.map(r => r.stage).filter(Boolean))].sort();
  options("stage", [["", "Full game"], ...stages.map(s => [s,s])]);
  if (!set.some(s => s.stage === "") && stages.length && !el("stage").value && autoStage===true) el("stage").value = stages[0];
  const view = set.filter(r => r.stage === el("stage").value);
  el("empty").hidden = view.length !== 0;
  el("results").hidden = !view.length;
  let rank = 0, last;
  el("rows").replaceChildren(...view.map((r,i) => {
    if (r.points !== last) rank = i + 1;
    last = r.points;
    const tr = document.createElement("tr");
    if (rank === 1) tr.className = "first";
    const day = new Date(r.received.replace(" ","T") + "Z").toLocaleDateString("en-GB");
    [rank, r.name, day, r.points.toLocaleString("en-GB")].forEach((value,k) => {
      const td = document.createElement("td");
      if (k === 2) td.className = "date";
      td.textContent = value;
      tr.appendChild(td);
    });
    return tr;
  }));
}
function logout() {
  sequence++;
  key = "";
  sessionStorage.removeItem("pbx-key");
  loaded = false;
  earlier = false;
  records = [];
  el("rows").replaceChildren();
  el("stage").replaceChildren();
  el("mode").replaceChildren();
  el("device").replaceChildren();
  el("who").textContent = el("title").textContent = el("notice").textContent = "";
  el("exit").hidden = el("league").hidden = true;
  el("join").hidden = false;
  el("key").value = "";
}
async function refresh() {
  const current = ++sequence;
  try {
    const response = await fetch("/api/board", {headers: {Authorization:"Bearer " + key}, redirect:"error"});
    if (current !== sequence) return;
    if (response.status === 401) {
      logout();
      el("notice").textContent = "This player key is invalid or has been revoked.";
      return;
    }
    if (!response.ok) throw Error();
    const data = await response.json();
    if (current !== sequence) return;
    sessionStorage.setItem("pbx-key", key);
    el("key").value = "";
    el("title").textContent = data.title;
    el("who").textContent = "Signed in as " + data.name;
    records = data.records;
    el("join").hidden = true;
    el("exit").hidden = el("league").hidden = false;
    options("mode", Object.entries(modes));
    options("device", Object.entries(devices));
    if(earlier && !records.some(old)) earlier=false;
    if (!loaded) {
      const first=records.find(r=>!old(r) && !r.stage) || records.find(r=>!old(r));
      if(first)el("device").value=first.device;
      chooseCategory();
    }else draw();
    loaded = true;
    el("notice").textContent = "Last updated " + new Date().toLocaleTimeString("en-GB");
  } catch {
    if (current === sequence) el("notice").textContent = "Could not load the leaderboard. Check your connection and try again.";
  }
}
el("login").onsubmit = e => { e.preventDefault(); key = el("key").value.trim(); refresh(); };
el("exit").onclick = logout;
el("refresh").onclick = refresh;
el("earlier").onclick=()=>{earlier=!earlier;chooseCategory();};
el("device").onchange=chooseCategory;
for (const id of ["mode","players","rules","stage"]) el(id).onchange = ()=>draw(id!=="stage");
setInterval(() => { if (loaded && !document.hidden) refresh(); }, 30000);
if (key) refresh();
