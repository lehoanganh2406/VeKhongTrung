// Dọn tài khoản do script MÔ PHỎNG / test tạo ra trên máy chủ (qua API Console của Nakama, cổng 7351).
// Chỉ xóa tài khoản có dấu hiệu mô phỏng — tài khoản người dùng thật tạo từ app KHÔNG bao giờ bị đụng tới:
//   • tài khoản mô phỏng: device id "sim-…" hoặc UUID trần (bản cũ), email @sim.vecuchitay.test hoặc @truong.vn / @nha.vn / @a.vn / @test.vn (bản cũ);
//   • tài khoản thật: app luôn đăng nhập khách bằng device id "airdraw-…"; email thật do người dùng nhập.
//   Tài khoản có device "airdraw-…" luôn được GIỮ, kể cả khi trùng dấu hiệu khác.
// Chạy: node cleanup_sim_accounts.mjs          → chỉ liệt kê (không xóa)
//       node cleanup_sim_accounts.mjs --yes    → xóa các tài khoản đã liệt kê
// Đọc NAKAMA_CONSOLE_USER / NAKAMA_CONSOLE_PASSWORD từ môi trường hoặc server/.env.
import { readFileSync } from "node:fs";

const CONSOLE = process.env.NAKAMA_CONSOLE_URL || "http://127.0.0.1:7351";
const SIM_EMAIL = /@(sim\.vecuchitay\.test|truong\.vn|nha\.vn|a\.vn|test\.vn)$/i;
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const SYSTEM_USER = "00000000-0000-0000-0000-000000000000";

function envFile() {
  try {
    const out = {};
    for (const line of readFileSync(new URL("../.env", import.meta.url), "utf8").split("\n")) {
      const m = line.match(/^([A-Z0-9_]+)=(.*)$/);
      if (m) out[m[1]] = m[2].trim();
    }
    return out;
  } catch { return {}; }
}

const env = { ...envFile(), ...process.env };
const yes = process.argv.includes("--yes");

async function api(path, token, method = "GET") {
  const r = await fetch(CONSOLE + path, { method, headers: { Authorization: `Bearer ${token}` } });
  if (!r.ok) throw new Error(`${method} ${path} → ${r.status}`);
  return r.status === 204 ? {} : r.json().catch(() => ({}));
}

function isSim(acc) {
  const devices = (acc.devices || []).map((d) => d.id);
  if (devices.some((d) => d.startsWith("airdraw-"))) return false;          // tạo từ app → giữ
  if (devices.some((d) => d.startsWith("sim-") || UUID.test(d))) return true;
  return !!acc.email && SIM_EMAIL.test(acc.email);
}

const auth = await fetch(CONSOLE + "/v2/console/authenticate", {
  method: "POST", headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ username: env.NAKAMA_CONSOLE_USER || "admin", password: env.NAKAMA_CONSOLE_PASSWORD || "password" }),
});
if (!auth.ok) { console.error("Không đăng nhập được Nakama Console:", auth.status); process.exit(1); }
const { token } = await auth.json();

const users = [];
let cursor = "";
do {
  const page = await api(`/v2/console/account${cursor ? "?cursor=" + encodeURIComponent(cursor) : ""}`, token);
  users.push(...(page.users || []));
  cursor = page.next_cursor || "";
} while (cursor);

const sim = [], keep = [];
for (const u of users) {
  if (u.id === SYSTEM_USER) continue;
  const acc = (await api(`/v2/console/account/${u.id}`, token)).account || {};
  (isSim(acc) ? sim : keep).push({ id: u.id, name: u.display_name || u.username, email: acc.email || "" });
}

console.log(`Giữ lại ${keep.length} tài khoản thật:`);
for (const k of keep) console.log(`  ✓ ${k.name}${k.email ? " <" + k.email + ">" : ""}`);
console.log(`Tài khoản mô phỏng: ${sim.length}`);
for (const s of sim) console.log(`  ✗ ${s.name}${s.email ? " <" + s.email + ">" : ""}`);
if (!yes) {
  console.log(sim.length ? "\n(Chưa xóa gì — chạy lại với --yes, hoặc make clean-sim CONFIRM=1, để xóa)" : "");
  process.exit(0);
}
let n = 0;
for (const s of sim) {
  try { await api(`/v2/console/account/${s.id}?record_deletion=true`, token, "DELETE"); n++; }
  catch (e) { console.error("  lỗi xóa", s.name, e.message); }
}
console.log(`Đã xóa ${n}/${sim.length} tài khoản mô phỏng.`);
