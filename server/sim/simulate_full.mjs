// Mô phỏng ĐẦY ĐỦ luồng app có tài khoản (stack phải đang chạy: make up):
//   (1) 2 người đăng ký tài khoản EMAIL (cổng phụ huynh, avatar) → đăng nhập lại bằng email/mật khẩu
//       → matchmaker ghép 2 người → vẽ thi (nét thật từ ai-service) → kiểm tra hồ sơ: điểm hạng, XP, thống kê, bảng xếp hạng.
//   (2) 1 KHÁCH (device id, tên "Bé …" do server đặt) → find_bot_match → đấu với BOT → hồ sơ vsBot +1.
//   Dọn: xóa mọi tài khoản đã tạo bằng delete_account, kể cả khi lỗi giữa chừng (KEEP=1 để giữ lại).
//   Tài khoản mô phỏng có dấu hiệu riêng: device "sim-…", email @sim.vecuchitay.test (cleanup_sim_accounts.mjs nhận ra).
// Chạy: cd server/sim && npm install && node simulate_full.mjs
import { Client } from "@heroiclabs/nakama-js";
import { randomUUID } from "node:crypto";

const HOST = process.env.NAKAMA_HOST || "127.0.0.1";
const PORT = process.env.NAKAMA_PORT || "7350";
const KEY = process.env.NAKAMA_SERVER_KEY || "defaultkey";
const AI = process.env.AI_URL || "http://127.0.0.1:8000";
const OP = { STATE: 1, STROKE_BATCH: 2, RESULT: 3 };
const RANK_WIN = 25, RANK_LOSS = -10, XP = { win: 30, draw: 15, lose: 10 };
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const dec = (d) => JSON.parse(typeof d === "string" ? d : new TextDecoder().decode(d));
const tag = Math.floor(Math.random() * 1e6);
let step = 0;
const ok = (msg) => console.log(`  ✓ ${++step}. ${msg}`);
const assert = (cond, msg) => { if (!cond) throw new Error("Sai: " + msg); };
const rpc = async (p, id, body = {}) => (await p.client.rpc(p.session, id, body)).payload;

async function connect(p) {
  p.socket = p.client.createSocket(false, false);
  await p.socket.connect(p.session, true);
  Object.assign(p, { matchId: null, result: null, phase: null, opponentPoints: 0 });
  return p;
}

async function registerEmail(name, avatar, created) {
  const email = `${name.toLowerCase().replace(/[^a-z]/g, "")}.${tag}@sim.vecuchitay.test`, password = "matkhau123";
  const display = `${name} ${tag % 1000}`;
  const client = new Client(KEY, HOST, PORT, false);
  await client.authenticateEmail(email, password, true, undefined, { display_name: display, avatar, parent_ok: "true" });
  // Đăng nhập lại như mở app trên máy khác (create = false)
  const session = await client.authenticateEmail(email, password, false);
  const p = { client, session, email };
  created.push(p);
  const prof = await rpc(p, "get_profile");
  assert(!prof.guest && prof.email === email && prof.displayName === display && prof.avatar === avatar, "hồ sơ sau đăng ký");
  p.name = prof.displayName;
  p.before = prof;
  ok(`Đăng ký + đăng nhập email: ${p.name} <${email}> (cấp ${prof.level}, hạng ${prof.rankPoints})`);
  return p;
}

async function botDrawing(category, difficulty) {
  const r = await fetch(`${AI}/bot/strokes?category=${category}&difficulty=${difficulty}`);
  if (!r.ok) throw new Error("ai-service /bot/strokes " + r.status);
  return r.json();
}

// Gửi nét theo thời gian thực, gom lô 100 ms như client Unity
async function drawLive(p, drawing) {
  const t0 = Date.now(), events = [];
  drawing.strokes.forEach((s, si) => s.x.forEach((x, i) => events.push({ si, x, y: s.y[i], t: s.t[i] })));
  events.sort((a, b) => a.t - b.t);
  let k = 0;
  while (k < events.length && p.phase === "DRAWING") {
    const now = Date.now() - t0, batch = {};
    while (k < events.length && events[k].t <= now) { const e = events[k++]; (batch[e.si] ||= []).push(e.x, e.y, e.t); }
    for (const [s, pts] of Object.entries(batch))
      await p.socket.sendMatchState(p.matchId, OP.STROKE_BATCH, JSON.stringify({ s: Number(s), p: pts }));
    await sleep(100);
  }
}

function wire(p, difficulty) {
  p.socket.onmatchdata = async (m) => {
    const d = dec(m.data);
    if (m.op_code === OP.STATE) {
      const started = d.phase === "DRAWING" && p.phase !== "DRAWING";
      p.phase = d.phase;
      if (started) { console.log(`    [${p.name}] vẽ đề "${d.prompt.vi}"`); drawLive(p, await botDrawing(d.prompt.id, difficulty)); }
    } else if (m.op_code === OP.STROKE_BATCH) p.opponentPoints += d.p.length / 3;
    else if (m.op_code === OP.RESULT) p.result = d;
  };
}

async function waitResult(players, timeoutMs = 90000) {
  const t0 = Date.now();
  while (players.some((p) => !p.result)) {
    if (Date.now() - t0 > timeoutMs) throw new Error("Hết thời gian chờ kết quả");
    await sleep(200);
  }
}

const me = (p) => p.result.players.find((x) => x.userId === p.session.user_id);
const outcomeOf = (p) => (p.result.draw || p.result.winner == null ? "draw" : p.result.winner === p.session.user_id ? "win" : "lose");

// Hồ sơ sau trận phải khớp kết quả: played +1, thắng/thua/hòa +1, XP theo kết quả, điểm hạng = rankAfter của trận
async function checkProfile(p, vsBot) {
  const after = await rpc(p, "get_profile"), b = p.before, out = outcomeOf(p), r = me(p);
  const key = { win: "won", lose: "lost", draw: "draw" }[out];
  assert(after.stats.played === b.stats.played + 1, `${p.name}: played`);
  assert(after.stats[key] === b.stats[key] + 1, `${p.name}: stats.${key}`);
  assert(after.stats.vsBot === b.stats.vsBot + (vsBot ? 1 : 0), `${p.name}: vsBot`);
  assert(after.xp === b.xp + XP[out], `${p.name}: XP ${b.xp}→${after.xp}`);
  const reason = p.result.reason;
  const expectRank = reason === "ai_unavailable" || out === "draw" ? b.rankPoints
    : Math.max(0, b.rankPoints + (out === "win" ? RANK_WIN : RANK_LOSS));
  assert(r.rankAfter === expectRank && after.rankPoints === expectRank, `${p.name}: hạng ${b.rankPoints}→${after.rankPoints} (mong ${expectRank})`);
  ok(`${p.name}: ${out.toUpperCase()} (${reason}) · hạng ${b.rankPoints}→${after.rankPoints} · XP ${b.xp}→${after.xp} (cấp ${after.level}) · ` +
     `trận ${after.stats.played} (thắng ${after.stats.won}, thua ${after.stats.lost}, hòa ${after.stats.draw}, bot ${after.stats.vsBot})`);
  return after;
}

async function emailDuel(created) {
  console.log("== 1. Hai tài khoản email đấu nhau ==");
  const a = await connect(await registerEmail("An", "cat", created));
  const b = await connect(await registerEmail("Binh", "fish", created));
  for (const [p, diff] of [[a, "hard"], [b, "easy"]]) {
    wire(p, diff);
    p.socket.onmatchmakermatched = async (mm) => { p.matchId = (await p.socket.joinMatch(mm.match_id)).match_id; };
    await p.socket.addMatchmaker("*", 2, 2);
  }
  await waitResult([a, b]);
  assert(a.result.players.length === 2 && !a.result.players.some((x) => x.isBot), "trận 2 người thật");
  assert(a.opponentPoints > 0 && b.opponentPoints > 0, "mỗi bên nhận nét đối thủ realtime");
  ok(`Matchmaker ghép ${a.name} ↔ ${b.name}, nhận nét đối thủ ${a.opponentPoints}/${b.opponentPoints} điểm`);
  await checkProfile(a, false);
  await checkProfile(b, false);
  const lb = await a.client.listLeaderboardRecords(a.session, "rank_points", [a.session.user_id, b.session.user_id], 10);
  const nameOf = { [a.session.user_id]: a.name, [b.session.user_id]: b.name };
  const owners = (lb.owner_records || []).map((r) => `${nameOf[r.owner_id]}=${r.score}`);
  assert(owners.length === 2, "bảng xếp hạng có cả 2 người");
  ok(`Bảng xếp hạng rank_points: ${owners.join(", ")}`);
  const h = await rpc(a, "match_history");
  assert(h.items.length >= 1, "lịch sử trận");
  ok(`Lịch sử trận của ${a.name}: ${h.items.length} trận`);
  [a, b].forEach((p) => p.socket.disconnect(false));
  return [a, b];
}

async function guestVsBot(created) {
  console.log("== 2. Khách đấu với BOT ==");
  const client = new Client(KEY, HOST, PORT, false);
  const session = await client.authenticateDevice("sim-" + randomUUID(), true);
  const g = { client, session };
  created.push(g);
  g.before = await rpc(g, "get_profile");
  g.name = g.before.displayName;
  assert(g.before.guest && /^Bé /.test(g.name), "khách có tên 'Bé …' do server đặt");
  ok(`Khách: ${g.name} (guest=${g.before.guest}, avatar ${g.before.avatar})`);
  await connect(g);
  wire(g, "normal");
  const m = await rpc(g, "find_bot_match", { difficulty: "normal" });
  g.matchId = (await g.socket.joinMatch(m.match_id)).match_id;
  await waitResult([g]);
  const bot = g.result.players.find((x) => x.isBot);
  assert(bot, "đối thủ là bot");
  ok(`Đối thủ BOT: ${bot.name}, AI nhận ra bot lúc ${bot.firstRecognizedMs ?? "—"} ms`);
  await checkProfile(g, true);
  g.socket.disconnect(false);
  return g;
}

async function cleanup(players) {
  for (const p of players) await rpc(p, "delete_account", { confirm: "XOA" });
  ok(`Dọn: đã xóa ${players.length} tài khoản mô phỏng`);
}

const created = [];   // mọi tài khoản đã tạo → xóa cả khi lỗi giữa chừng
try {
  const [a, b] = await emailDuel(created);
  const g = await guestVsBot(created);
  if (!process.env.KEEP) await cleanup(created.splice(0));
  console.log(`OK — mô phỏng đầy đủ hoàn tất (${step} bước)`);
  process.exit(0);
} catch (e) {
  console.error("LỖI:", e && e.message ? e.message : e);
  if (e && typeof e.json === "function") console.error(await e.json().catch(() => ""));
  if (!process.env.KEEP) for (const p of created) await rpc(p, "delete_account", { confirm: "XOA" }).catch(() => {});
  process.exit(1);
}
