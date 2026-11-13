// Unit test logic TÀI KHOẢN + ĐỒNG BỘ TIẾN ĐỘ (không cần server): nạp build/index.js vào sandbox, dùng nk giả.
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const ctx = { nkruntime: { OverrideOperator: { SET: 3 }, SortOrder: { DESCENDING: 1 }, Operator: { SET: 3 } } };
vm.createContext(ctx);
vm.runInContext(readFileSync(new URL("../build/index.js", import.meta.url), "utf8"), ctx);
const J = (x) => JSON.parse(JSON.stringify(x));

// nk giả: localcache, storage, sql (users), bcrypt (đảo chuỗi cho đơn giản), uuid
function fakeNk({ users = [] } = {}) {
  const cache = new Map(), store = new Map();
  let uid = 0;
  const key = (c, k, u) => `${u}/${c}/${k}`;
  return {
    users, store, cache,
    localcacheGet: (k) => cache.get(k),
    localcachePut: (k, v) => cache.set(k, v),
    uuidv4: () => `${(++uid).toString(16).padStart(8, "0")}-1111-4111-8111-111111111111`,
    bcryptHash: (p) => "h:" + p,
    bcryptCompare: (h, p) => h === "h:" + p,
    sqlQuery: (q, a) => {
      if (q.includes("lower(display_name)")) return users.filter((u) => u.display_name.toLowerCase() === a[0].toLowerCase() && u.id !== a[1]);
      if (q.includes("WHERE email")) return users.filter((u) => u.email === a[0]).map((u) => ({ id: u.id }));
      return [];
    },
    sqlExec: (q, a) => { const u = users.find((x) => x.id === a[1]); if (u) u.password = a[0]; },
    storageRead: (reqs) => reqs.map((r) => store.get(key(r.collection, r.key, r.userId))).filter(Boolean),
    storageWrite: (ws) => ws.forEach((w) => store.set(key(w.collection, w.key, w.userId), { key: w.key, value: J(w.value) })),
    storageDelete: (ds) => ds.forEach((d) => store.delete(key(d.collection, d.key, d.userId))),
    httpRequest: () => ({ code: 200, body: "{}" }),
    accountGetId: (id) => ({ user: users.find((u) => u.id === id) || {}, email: (users.find((u) => u.id === id) || {}).email }),
    accountUpdateId: () => {},
  };
}
const logger = { info() {}, warn() {}, error() {}, debug() {} };
const throwsKey = (fn, key) => assert.throws(fn, (e) => typeof e.message === "string" && e.message.startsWith(key + ":"), key);

test("email: chuẩn hóa + hợp lệ", () => {
  assert.equal(ctx.normalizeEmail("  Be.Na@Gmail.COM "), "be.na@gmail.com");
  for (const ok of ["a@b.vn", "be.na+1@truong.edu.vn"]) assert.ok(ctx.isValidEmail(ok), ok);
  for (const bad of ["", "abc", "a@b", "a b@c.vn", "@c.vn", "a@.v"]) assert.ok(!ctx.isValidEmail(bad), bad);
});

test("mật khẩu ≥ 8 ký tự", () => {
  assert.equal(ctx.validatePassword("1234567"), "PASSWORD_SHORT");
  assert.equal(ctx.validatePassword("12345678"), null);
  assert.equal(ctx.validatePassword(null), "PASSWORD_SHORT");
  assert.equal(ctx.validatePassword("x".repeat(129)), "PASSWORD_LONG");
});

test("tên hiển thị: độ dài, ký tự, tiếng Việt", () => {
  assert.equal(ctx.validateDisplayName("Na"), "NAME_SHORT");
  assert.equal(ctx.validateDisplayName("x".repeat(21)), "NAME_LONG");
  assert.equal(ctx.validateDisplayName("Bé Na 2018"), null);
  assert.equal(ctx.validateDisplayName("Nguyễn Thị Ánh"), null);
  assert.equal(ctx.validateDisplayName("Na<script>"), "NAME_CHARS");
  assert.equal(ctx.cleanDisplayName("  Bé   Na  "), "Bé Na");
});

test("lọc từ ngữ không phù hợp (có dấu, không dấu, lách ký tự) nhưng không chặn từ thường", () => {
  for (const bad of ["dm may", "Đ.M", "vcl", "Fuck you", "f.u.c.k", "đồ chó chết", "thằng ngu"]) assert.ok(ctx.isProfane(bad), bad);
  for (const ok of ["Bé Na", "Các bạn nhỏ", "Lớn rồi", "Cún con", "Đức Minh", "Mít Ướt"]) assert.ok(!ctx.isProfane(ok), ok);
});

test("cấp độ theo XP", () => {
  assert.equal(ctx.levelFromXp(0), 1);
  assert.equal(ctx.levelFromXp(49), 1);
  assert.equal(ctx.levelFromXp(50), 2);
  assert.equal(ctx.levelFromXp(200), 3);
});

test("mã đặt lại mật khẩu luôn 6 chữ số", () => {
  const nk = fakeNk();
  for (let i = 0; i < 50; i++) assert.match(ctx.makeResetCode(nk), /^\d{6}$/);
});

test("giới hạn tần suất: vượt ngưỡng → RATE_LIMITED", () => {
  const nk = fakeNk();
  const max = ctx.RATE_LIMITS.resetRequest.max;
  for (let i = 0; i < max; i++) ctx.rateLimit(nk, "resetRequest", "a@b.vn");
  throwsKey(() => ctx.rateLimit(nk, "resetRequest", "a@b.vn"), "RATE_LIMITED");
  ctx.rateLimit(nk, "resetRequest", "khac@b.vn");   // người khác không bị ảnh hưởng
});

test("đăng ký email: kiểm tra email, mật khẩu, phụ huynh, tên trùng", () => {
  const nk = fakeNk({ users: [{ id: "u1", email: "co@roi.vn", display_name: "Bé Na" }] });
  const reg = (email, password, vars) => ctx.beforeAuthenticateEmail({ clientIp: "1.2.3." + Math.random() }, logger, nk,
    { create: true, account: { email, password, vars } });
  throwsKey(() => reg("sai", "12345678", { display_name: "Bé Bi", parent_ok: "true" }), "EMAIL_INVALID");
  throwsKey(() => reg("moi@a.vn", "123", { display_name: "Bé Bi", parent_ok: "true" }), "PASSWORD_SHORT");
  throwsKey(() => reg("moi@a.vn", "12345678", { display_name: "Bé Bi" }), "PARENT_CONSENT_REQUIRED");
  throwsKey(() => reg("moi@a.vn", "12345678", { display_name: "bé na", parent_ok: "true" }), "NAME_TAKEN");
  throwsKey(() => reg("moi@a.vn", "12345678", { display_name: "vcl", parent_ok: "true" }), "NAME_PROFANE");
  const ok = reg(" Moi@A.vn ", "12345678", { display_name: "Bé Bi", parent_ok: "true", avatar: "cat" });
  assert.equal(ok.account.email, "moi@a.vn");
  // Đăng nhập (email đã có) không cần tên/phụ huynh
  const login = ctx.beforeAuthenticateEmail({ clientIp: "9.9.9.9" }, logger, nk, { create: true, account: { email: "co@roi.vn", password: "x" } });
  assert.equal(login.account.email, "co@roi.vn");
});

test("quên mật khẩu: mã đúng đổi được mật khẩu, mã sai bị đếm, hết lần thì khóa", () => {
  const users = [{ id: "u1", email: "be@na.vn", display_name: "Bé Na", password: "h:cu12345" }];
  const nk = fakeNk({ users });
  let mailed = null;
  nk.httpRequest = (url, m, h, body) => { mailed = JSON.parse(body); return { code: 200, body: "{}" }; };
  const c = { clientIp: "5.5.5.5", env: { INTERNAL_TOKEN: "t" } };
  const r = JSON.parse(ctx.rpcPasswordResetRequest(c, logger, nk, JSON.stringify({ email: "BE@na.vn" })));
  assert.ok(r.sent);
  const code = mailed.text.match(/\d{6}/)[0];
  // Email không tồn tại cũng trả ok (không lộ thông tin)
  assert.ok(JSON.parse(ctx.rpcPasswordResetRequest(c, logger, nk, JSON.stringify({ email: "khong@co.vn" }))).sent);
  const wrong = code === "000000" ? "111111" : "000000";
  throwsKey(() => ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code: wrong, new_password: "moi12345" })), "CODE_INVALID");
  throwsKey(() => ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code, new_password: "ngan" })), "PASSWORD_SHORT");
  ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code, new_password: "moi12345" }));
  assert.equal(users[0].password, "h:moi12345");
  // Mã đã dùng → hết hạn
  throwsKey(() => ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code, new_password: "khac1234" })), "CODE_EXPIRED");
  // Sai quá số lần → khóa
  ctx.rpcPasswordResetRequest({ clientIp: "6.6.6.6", env: {} }, logger, nk, JSON.stringify({ email: "be@na.vn" }));
  for (let i = 0; i < ctx.RESET_MAX_ATTEMPTS; i++)
    assert.throws(() => ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code: "abc", new_password: "moi12345" })));
  throwsKey(() => ctx.rpcPasswordResetConfirm(c, logger, nk, JSON.stringify({ email: "be@na.vn", code: "123456", new_password: "moi12345" })), "CODE_LOCKED");
});

test("gộp tiến độ: sao cao nhất, sticker hợp, bộ sưu tập theo updatedAt, version tăng", () => {
  const server = ctx.sanitizeProgress({ version: 5, stars: { a: 2, b: 3 }, stickers: ["cat"],
    collection: [{ id: "d1", title: "Mèo", updatedAt: 100 }, { id: "d2", title: "Cũ", updatedAt: 100 }] });
  const client = ctx.sanitizeProgress({ version: 3, stars: { a: 3, b: 1, c: 1 }, stickers: ["dog", "cat"],
    collection: [{ id: "d2", title: "Mới", updatedAt: 200 }, { id: "d1", deleted: true, updatedAt: 50 }, { id: "d3", title: "Cá", updatedAt: 10 }] });
  const m = J(ctx.mergeProgress(server, client));
  assert.deepEqual(m.stars, { a: 3, b: 3, c: 1 });
  assert.deepEqual(m.stickers.sort(), ["cat", "dog"]);
  const byId = Object.fromEntries(m.collection.map((d) => [d.id, d]));
  assert.equal(byId.d1.deleted, false, "bia mộ cũ hơn không thắng");
  assert.equal(byId.d2.title, "Mới");
  assert.ok(byId.d3);
  assert.equal(m.version, 6);
});

test("làm sạch tiến độ: chặn giá trị bậy", () => {
  const p = J(ctx.sanitizeProgress({ version: -3, stars: { a: 99, b: "x", c: -1 }, stickers: [1, "ok", "ok"], collection: [{ id: 5 }, null] }));
  assert.deepEqual(p.stars, { a: 3, c: 0 });
  assert.deepEqual(p.stickers, ["ok"]);
  assert.equal(p.collection.length, 0);
  assert.equal(p.version, 0);
});

test("so sánh phiên bản app", () => {
  assert.equal(ctx.compareVersion("1.2.10", "1.2.9"), 1);
  assert.equal(ctx.compareVersion("1.0", "1.0.0"), 0);
  assert.equal(ctx.compareVersion("0.9.5", "1.0.0"), -1);
});
