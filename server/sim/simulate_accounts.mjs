// Mô phỏng HỆ THỐNG TÀI KHOẢN đầu-cuối (stack phải đang chạy: make up, có Mailpit — COMPOSE_PROFILES=dev):
//   đăng ký email (kiểm tra dữ liệu) → đăng nhập / sai mật khẩu → khách chơi rồi liên kết email (giữ tiến độ)
//   → đồng bộ tiến độ có xung đột giữa 2 thiết bị → đổi tên/avatar → đổi mật khẩu → quên mật khẩu (mã qua Mailpit)
//   → giới hạn tần suất → app_config → xóa tài khoản.
// Chạy: cd server/sim && npm install && node simulate_accounts.mjs
import { Client } from "@heroiclabs/nakama-js";
import { randomUUID } from "node:crypto";

const HOST = process.env.NAKAMA_HOST || "127.0.0.1";
const PORT = process.env.NAKAMA_PORT || "7350";
const KEY = process.env.NAKAMA_SERVER_KEY || "defaultkey";
const HTTP_KEY = process.env.NAKAMA_HTTP_KEY || "doi-http-key";
const MAILPIT = process.env.MAILPIT_URL || "http://127.0.0.1:8025";
const client = () => new Client(KEY, HOST, PORT, false);
const tag = Math.floor(Math.random() * 1e6);
let step = 0;
const ok = (msg) => console.log(`  ✓ ${++step}. ${msg}`);

async function errorKey(promise) {
  try { await promise; } catch (e) {
    let body = e;
    if (e && typeof e.json === "function") { try { body = await e.json(); } catch { body = { message: String(e.status) }; } }
    const msg = (body && (body.message || body.error)) || String(e);
    return { key: String(msg).split(":")[0], status: e.status, msg };
  }
  throw new Error("Mong đợi lỗi nhưng thành công");
}
const expectKey = async (p, key, what) => {
  const r = await errorKey(p);
  if (r.key !== key) throw new Error(`${what}: mong đợi ${key}, nhận ${r.msg}`);
  ok(`${what} → ${key}`);
};
const rpc = async (c, s, id, body) => (await c.rpc(s, id, body)).payload;
// RPC trước đăng nhập bằng HTTP key (POST — như SDK Unity; rpcHttpKey của nakama-js dùng GET sai định dạng payload)
async function httpRpc(id, body) {
  const r = await fetch(`http://${HOST}:${PORT}/v2/rpc/${id}?http_key=${encodeURIComponent(HTTP_KEY)}&unwrap`,
    { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
  if (!r.ok) throw r;
  return { payload: await r.json() };
}

async function latestCodeFor(email, notBefore) {
  for (let i = 0; i < 30; i++) {
    const list = await (await fetch(`${MAILPIT}/api/v1/search?query=${encodeURIComponent("to:" + email)}`)).json();
    const m = (list.messages || []).find((x) => new Date(x.Created).getTime() >= notBefore - 1000);
    if (m) {
      const full = await (await fetch(`${MAILPIT}/api/v1/message/${m.ID}`)).json();
      const code = (full.Text || "").match(/\b\d{6}\b/);
      if (code) return code[0];
    }
    await new Promise((r) => setTimeout(r, 300));
  }
  throw new Error("Không thấy email mã đặt lại trong Mailpit");
}

async function main() {
  console.log("== Tài khoản: đăng ký email ==");
  const email = `be.na.${tag}@sim.vecuchitay.test`, pass = "matkhau123", name = `Bé Na ${tag % 1000}`;
  const vars = { display_name: name, avatar: "cat", parent_ok: "true" };
  const c = client();
  await expectKey(c.authenticateEmail("khong-phai-email", pass, true, undefined, vars), "EMAIL_INVALID", "Email sai định dạng");
  await expectKey(c.authenticateEmail(email, "1234567", true, undefined, vars), "PASSWORD_SHORT", "Mật khẩu 7 ký tự");
  await expectKey(c.authenticateEmail(email, pass, true, undefined, { ...vars, parent_ok: "" }), "PARENT_CONSENT_REQUIRED", "Thiếu cổng phụ huynh");
  await expectKey(c.authenticateEmail(email, pass, true, undefined, { ...vars, display_name: "vcl" }), "NAME_PROFANE", "Tên tục");
  await expectKey(c.authenticateEmail(email, pass, true, undefined, { ...vars, display_name: "Na" }), "NAME_SHORT", "Tên 2 ký tự");
  const s1 = await c.authenticateEmail(email, pass, true, undefined, vars);
  created.push([c, s1]);
  let prof = await rpc(c, s1, "get_profile", {});
  if (prof.guest || prof.displayName !== name || prof.avatar !== "cat" || prof.level !== 1) throw new Error("Hồ sơ sai: " + JSON.stringify(prof));
  ok(`Đăng ký ${email} → hồ sơ "${prof.displayName}", cấp ${prof.level}`);
  await expectKey(client().authenticateEmail(`khac.${tag}@sim.vecuchitay.test`, pass, true, undefined, { ...vars, display_name: name.toUpperCase() }),
    "NAME_TAKEN", "Tên trùng (khác hoa/thường)");

  console.log("== Đăng nhập ==");
  const s1b = await client().authenticateEmail(email, pass, false);
  if (s1b.user_id !== s1.user_id) throw new Error("Đăng nhập ra user khác");
  ok("Đăng nhập đúng mật khẩu, refresh token có sẵn: " + !!s1b.refresh_token);
  const wrong = await errorKey(client().authenticateEmail(email, "sai-mat-khau", false));
  if (wrong.status !== 401) throw new Error("Sai mật khẩu phải 401, nhận " + wrong.status);
  ok("Sai mật khẩu → 401");
  const refreshed = await c.sessionRefresh(s1b);
  if (!refreshed.token) throw new Error("Làm mới phiên thất bại");
  ok("Làm mới phiên bằng refresh token");

  console.log("== Khách → liên kết email (giữ tiến độ) ==");
  const g = client();
  const gs = await g.authenticateDevice("sim-" + randomUUID(), true);
  created.push([g, gs]);
  let gp = await rpc(g, gs, "get_profile", {});
  if (!gp.guest || !/^Bé /.test(gp.displayName)) throw new Error("Hồ sơ khách sai: " + JSON.stringify(gp));
  ok(`Khách "${gp.displayName}" (guest=true)`);
  await rpc(g, gs, "progress_sync", { version: 0, stars: { "upper_A": 3, "upper_B": 1 }, stickers: ["cat"],
    collection: [{ id: "d-khach", title: "Mèo", source: "free", createdAt: Date.now(), updatedAt: Date.now() }],
    drawings: { "d-khach": [{ x: [1, 500, 900], y: [1, 500, 900] }] } });
  ok("Khách lưu tiến độ (2 màn, 1 sticker, 1 bức vẽ)");
  const gEmail = `khach.${tag}@sim.vecuchitay.test`;
  await expectKey(g.linkEmail(gs, { email: gEmail, password: pass, vars: {} }), "PARENT_CONSENT_REQUIRED", "Liên kết thiếu phụ huynh");
  await g.linkEmail(gs, { email: gEmail, password: pass, vars: { parent_ok: "true" } });
  const gLogin = await client().authenticateEmail(gEmail, pass, false);
  if (gLogin.user_id !== gs.user_id) throw new Error("Liên kết xong đăng nhập email phải cùng user");
  gp = await rpc(g, gLogin, "get_profile", {});
  const gprog = (await rpc(g, gLogin, "progress_get", {})).progress;
  if (gp.guest || gprog.stars.upper_A !== 3) throw new Error("Mất tiến độ sau liên kết");
  ok("Liên kết email → cùng user id, guest=false, tiến độ còn nguyên");

  console.log("== Đồng bộ tiến độ: xung đột 2 thiết bị ==");
  const devA = await rpc(c, s1, "progress_sync", { version: 0, stars: { a: 2, b: 3 }, stickers: ["dog"],
    collection: [{ id: "d1", title: "Nhà", source: "free", createdAt: 1, updatedAt: 100 }], drawings: { d1: [{ x: [0, 10], y: [0, 10] }] } });
  const devB = await rpc(c, s1b, "progress_sync", { version: 0, stars: { a: 3, b: 1, c: 1 }, stickers: ["cat"],
    collection: [{ id: "d1", title: "Nhà (sửa)", source: "free", createdAt: 1, updatedAt: 200 }], knownDrawingIds: [] });
  const m = devB.progress;
  if (m.stars.a !== 3 || m.stars.b !== 3 || m.stars.c !== 1 || m.stickers.length !== 2 || m.version <= devA.progress.version)
    throw new Error("Gộp sai: " + JSON.stringify(m));
  if (m.collection[0].title !== "Nhà (sửa)" || !devB.drawings.d1) throw new Error("Bộ sưu tập gộp sai / thiếu nét: " + JSON.stringify(devB));
  ok(`Gộp: sao cao nhất ${JSON.stringify(m.stars)}, sticker ${m.stickers}, bản sửa mới hơn thắng, version ${m.version}, thiết bị B nhận nét d1`);

  console.log("== Hồ sơ ==");
  await expectKey(c.rpc(s1, "update_profile", { avatar: "khong-co" }), "AVATAR_INVALID", "Avatar lạ");
  await expectKey(c.rpc(s1, "update_profile", { display_name: gp.displayName }), "NAME_TAKEN", "Đổi sang tên người khác");
  prof = await rpc(c, s1, "update_profile", { display_name: `Na Vui ${tag % 1000}`, avatar: "bird" });
  ok(`Đổi tên/avatar → "${prof.displayName}" / ${prof.avatar}`);

  console.log("== Đổi mật khẩu ==");
  await expectKey(c.rpc(s1, "change_password", { old_password: "sai", new_password: "moi123456" }), "WRONG_PASSWORD", "Mật khẩu cũ sai");
  await rpc(c, s1, "change_password", { old_password: pass, new_password: "moi123456" });
  await client().authenticateEmail(email, "moi123456", false);
  ok("Đổi mật khẩu → đăng nhập được bằng mật khẩu mới");

  console.log("== Quên mật khẩu (mã qua email — Mailpit) ==");
  const t0 = Date.now();
  const req = (await httpRpc("password_reset_request", { email: email.toUpperCase() })).payload;
  if (!req.sent) throw new Error("Yêu cầu đặt lại thất bại");
  const code = await latestCodeFor(email, t0);
  ok(`Mã 6 số đến hộp thư Mailpit (${code.replace(/\d{4}$/, "****")})`);
  const ghost = (await httpRpc("password_reset_request", { email: `khong.ton.tai.${tag}@x.vn` })).payload;
  if (!ghost.sent) throw new Error("Email không tồn tại cũng phải trả ok");
  ok("Email không tồn tại vẫn trả ok (không lộ thông tin)");
  const bad = code === "000000" ? "111111" : "000000";
  await expectKey(httpRpc("password_reset_confirm", { email, code: bad, new_password: "datlai123" }), "CODE_INVALID", "Mã sai");
  await httpRpc("password_reset_confirm", { email, code, new_password: "datlai123" });
  await client().authenticateEmail(email, "datlai123", false);
  ok("Mã đúng → đặt lại mật khẩu, đăng nhập được");
  await expectKey(httpRpc("password_reset_confirm", { email, code, new_password: "lan2xxxx" }), "CODE_EXPIRED", "Dùng lại mã cũ");

  console.log("== Giới hạn tần suất ==");
  const spam = `spam.${tag}@x.vn`;
  let limited = null;
  for (let i = 0; i < 6 && !limited; i++) {
    try { await httpRpc("password_reset_request", { email: spam }); }
    catch (e) { limited = await errorKey(Promise.reject(e)); }
  }
  if (!limited || limited.key !== "RATE_LIMITED") throw new Error("Không bị giới hạn tần suất");
  ok("Xin mã liên tục → RATE_LIMITED");

  console.log("== Cấu hình app ==");
  const cfg = (await httpRpc("app_config", {})).payload;
  if (!cfg.min_version || !cfg.avatars?.length) throw new Error("app_config sai");
  ok(`app_config: min_version ${cfg.min_version}, ${cfg.avatars.length} avatar`);

  console.log("== Xóa tài khoản ==");
  const s1c = await client().authenticateEmail(email, "datlai123", false);
  await expectKey(c.rpc(s1c, "delete_account", {}), "CONFIRM_REQUIRED", "Xóa không xác nhận");
  const del = await rpc(c, s1c, "delete_account", { confirm: "XOA" });
  ok(`Xóa tài khoản (${del.records} bản ghi lưu trữ)`);
  const after = await errorKey(client().authenticateEmail(email, "datlai123", false));
  if (after.status !== 401 && after.status !== 404) throw new Error("Tài khoản đã xóa vẫn đăng nhập được: " + after.status);
  ok("Đăng nhập lại sau khi xóa → bị từ chối");
  // dọn tài khoản khách đã liên kết
  await rpc(g, gLogin, "delete_account", { confirm: "XOA" });

  console.log(`OK — mô phỏng tài khoản hoàn tất (${step} bước)`);
}

// Lỗi giữa chừng → vẫn xóa các tài khoản đã tạo (dùng phiên đầu tiên — đổi mật khẩu không làm phiên cũ mất hiệu lực)
const created = [];
main().then(() => process.exit(0)).catch(async (e) => {
  console.error("LỖI:", e);
  for (const [c, s] of created) await c.rpc(s, "delete_account", { confirm: "XOA" }).catch(() => {});
  process.exit(1);
});
