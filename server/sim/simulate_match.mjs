// Mô phỏng: (1) hai người chơi được matchmaker ghép, vẽ thi một trận; (2) một người chơi gọi find_bot_match.
// Nét vẽ lấy từ ai-service (/bot/strokes) và gửi theo lô ~100 ms giống client Unity.
// Chạy: cd server/sim && npm install && node simulate_match.mjs   (stack phải đang chạy: make up)
import { Client } from "@heroiclabs/nakama-js";
import { randomUUID } from "node:crypto";

const HOST = process.env.NAKAMA_HOST || "127.0.0.1";
const PORT = process.env.NAKAMA_PORT || "7350";
const KEY = process.env.NAKAMA_SERVER_KEY || "defaultkey";
const AI = process.env.AI_URL || "http://127.0.0.1:8000";
const OP = { STATE: 1, STROKE_BATCH: 2, RESULT: 3 };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const dec = (d) => JSON.parse(typeof d === "string" ? d : new TextDecoder().decode(d));

const RUN = Math.floor(Math.random() * 900 + 100);
const created = [];   // mọi tài khoản mô phỏng → xóa khi xong (kể cả khi lỗi)
async function cleanup() {
  for (const p of created.splice(0)) await p.client.rpc(p.session, "delete_account", { confirm: "XOA" }).catch(() => {});
}   // tên hiển thị không được trùng → thêm số lần chạy

async function makePlayer(baseName) {
  const name = `${baseName} ${RUN}`;
  const client = new Client(KEY, HOST, PORT, false);
  const session = await client.authenticateDevice("sim-" + randomUUID(), true, name + "_" + Math.floor(Math.random() * 1e6));
  created.push({ client, session });
  await client.updateAccount(session, { display_name: name });
  const socket = client.createSocket(false, false);
  await socket.connect(session, true);
  return { name, client, session, socket, matchId: null, result: null, phase: null, opponentPoints: 0 };
}

async function botDrawing(category, difficulty) {
  const r = await fetch(`${AI}/bot/strokes?category=${category}&difficulty=${difficulty}`);
  if (!r.ok) throw new Error("ai-service /bot/strokes " + r.status);
  return r.json();
}

// Gửi nét theo thời gian thực, gom lô 100 ms
async function drawLive(p, drawing) {
  const t0 = Date.now();
  const events = [];
  drawing.strokes.forEach((s, si) => s.x.forEach((x, i) => events.push({ si, x, y: s.y[i], t: s.t[i] })));
  events.sort((a, b) => a.t - b.t);
  let k = 0;
  while (k < events.length && p.phase === "DRAWING") {
    const now = Date.now() - t0;
    const batch = {};
    while (k < events.length && events[k].t <= now) {
      const e = events[k++];
      (batch[e.si] ||= []).push(e.x, e.y, e.t);
    }
    for (const [s, pts] of Object.entries(batch))
      await p.socket.sendMatchState(p.matchId, OP.STROKE_BATCH, JSON.stringify({ s: Number(s), p: pts }));
    await sleep(100);
  }
}

function wire(p, onDrawing) {
  p.socket.onmatchdata = (m) => {
    const d = dec(m.data);
    if (m.op_code === OP.STATE) {
      if (d.phase !== p.phase) console.log(`  [${p.name}] pha ${d.phase} (đề: ${d.prompt ? d.prompt.vi : "?"})`);
      const started = d.phase === "DRAWING" && p.phase !== "DRAWING";
      p.phase = d.phase;
      p.prompt = d.prompt;
      if (started) onDrawing(d.prompt.id);
    } else if (m.op_code === OP.STROKE_BATCH) {
      p.opponentPoints += d.p.length / 3;
    } else if (m.op_code === OP.RESULT) {
      p.result = d;
    }
  };
}

async function waitResult(players, timeoutMs = 90000) {
  const t0 = Date.now();
  while (players.some((p) => !p.result)) {
    if (Date.now() - t0 > timeoutMs) throw new Error("Hết thời gian chờ kết quả");
    await sleep(200);
  }
}

function report(p) {
  const r = p.result;
  const me = r.players.find((x) => x.name === p.name) || r.players[0];
  const outcome = r.draw ? "HÒA" : r.winner === me.userId ? "THẮNG" : "THUA";
  console.log(`  ${p.name}: ${outcome} | AI nhận ra lúc ${me.firstRecognizedMs ?? "—"} ms | p=${me.finalProb.toFixed(2)} | ` +
    `hạng ${me.rankBefore}→${me.rankAfter} | nhận ${p.opponentPoints} điểm nét của đối thủ | lý do: ${r.reason}`);
}

async function pvp() {
  console.log("== Trận 1: người vs người (matchmaker) ==");
  const a = await makePlayer("Alice"), b = await makePlayer("Bob");
  for (const [p, diff] of [[a, "hard"], [b, "easy"]]) {
    wire(p, async (cat) => drawLive(p, await botDrawing(cat, diff)));
    p.socket.onmatchmakermatched = async (mm) => {
      const match = await p.socket.joinMatch(mm.match_id);
      p.matchId = match.match_id;
      console.log(`  [${p.name}] vào trận ${p.matchId}`);
    };
    await p.socket.addMatchmaker("*", 2, 2);
  }
  await waitResult([a, b]);
  report(a); report(b);
  // Gửi dữ liệu sai định dạng: server phải bỏ qua, không sập
  await a.socket.sendMatchState(a.matchId, OP.STROKE_BATCH, "{not json").catch(() => {});
  const h = await a.client.rpc(a.session, "match_history", {});
  console.log(`  Lịch sử của Alice: ${h.payload.items.length} trận`);
  [a, b].forEach((p) => p.socket.disconnect(false));
  return [a, b];
}

async function vsBot() {
  console.log("== Trận 2: người vs BOT (find_bot_match) ==");
  const c = await makePlayer("Chi");
  wire(c, async (cat) => drawLive(c, await botDrawing(cat, "normal")));
  const rpc = await c.client.rpc(c.session, "find_bot_match", { difficulty: "normal" });
  const match = await c.socket.joinMatch(rpc.payload.match_id);
  c.matchId = match.match_id;
  await waitResult([c]);
  report(c);
  const bot = c.result.players.find((x) => x.isBot);
  console.log(`  Bot: ${bot.name} (is_bot=${bot.isBot}), AI nhận ra lúc ${bot.firstRecognizedMs ?? "—"} ms`);
  c.socket.disconnect(false);
}

async function leaveMidMatch() {
  console.log("== Trận 3: một người thoát giữa trận ==");
  const d = await makePlayer("Dung"), e = await makePlayer("Em");
  for (const p of [d, e]) {
    wire(p, async () => {
      if (p === e) { await sleep(2000); console.log(`  [${e.name}] thoát!`); p.socket.disconnect(false); }
    });
    p.socket.onmatchmakermatched = async (mm) => { p.matchId = (await p.socket.joinMatch(mm.match_id)).match_id; };
    await p.socket.addMatchmaker("*", 2, 2);
  }
  await waitResult([d]);
  console.log(`  Dung: ${d.result.winner === d.result.players.find((x) => x.name === d.name).userId ? "THẮNG" : "?"} (lý do: ${d.result.reason})`);
  d.socket.disconnect(false);
}

try {
  await pvp();
  await vsBot();
  await leaveMidMatch();
  if (!process.env.KEEP) await cleanup();
  console.log("OK — mô phỏng hoàn tất (đã xóa tài khoản mô phỏng)");
  process.exit(0);
} catch (e) {
  console.error("LỖI:", e);
  if (!process.env.KEEP) await cleanup();
  process.exit(1);
}
