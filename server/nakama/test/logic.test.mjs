// Unit test logic module Nakama (không cần server): nạp build/index.js vào sandbox Node và gọi các hàm thuần.
// Chạy: npm test   (tự build trước)
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import vm from "node:vm";

const ctx = { nkruntime: { OverrideOperator: { SET: 3 }, SortOrder: { DESCENDING: 1 }, Operator: { SET: 3 } } };
vm.createContext(ctx);
vm.runInContext(readFileSync(new URL("../build/index.js", import.meta.url), "utf8"), ctx);
const { decideWinner, parseStrokeBatch, appendBatch, PROMPTS, MAX_POINTS_PER_BATCH, MAX_POINTS_PER_PLAYER } = ctx;

const S = (ms, p) => ({ first_recognized_ms: ms, final_prob: p, top3: [] });

test("AI nhận ra sớm hơn thì thắng", () => {
  assert.equal(decideWinner("a", S(3000, 0.6), "b", S(5000, 0.99)), "a");
  assert.equal(decideWinner("a", S(null, 0.9), "b", S(9000, 0.55)), "b");
});

test("nhận ra gần như cùng lúc → so xác suất; chênh nhỏ → hòa", () => {
  assert.equal(decideWinner("a", S(4000, 0.6), "b", S(4250, 0.9)), "b");
  assert.equal(decideWinner("a", S(4000, 0.80), "b", S(4100, 0.81)), null);
  assert.equal(decideWinner("a", S(null, 0.10), "b", S(null, 0.12)), null);
  assert.equal(decideWinner("a", S(null, 0.4), "b", S(null, 0.2)), "a");
});

test("lô nét hợp lệ được nhận, sai định dạng bị loại", () => {
  assert.deepEqual(JSON.parse(JSON.stringify(parseStrokeBatch('{"s":0,"p":[1,2,3,4,5,6]}'))), { s: 0, p: [1, 2, 3, 4, 5, 6] });
  for (const bad of ["{not json", '{"s":-1,"p":[1,2,3]}', '{"s":0,"p":[1,2]}', '{"s":0,"p":[1,"x",3]}',
                     '{"s":0.5,"p":[1,2,3]}', '{"s":0,"p":[1e9,2,3]}', '{"s":0,"p":[]}', "x".repeat(20000)])
    assert.equal(parseStrokeBatch(bad), null, bad.slice(0, 30));
  const tooMany = Array(3 * (MAX_POINTS_PER_BATCH + 1)).fill(1);
  assert.equal(parseStrokeBatch(JSON.stringify({ s: 0, p: tooMany })), null);
});

test("giới hạn tổng số điểm mỗi người chơi", () => {
  const strokes = [];
  const batch = { s: 0, p: Array(3 * 300).fill(5) };
  let ok = 0;
  for (let i = 0; i < 100; i++) if (appendBatch(strokes, batch)) ok++;
  assert.ok(ok * 300 <= MAX_POINTS_PER_PLAYER);
  assert.equal(strokes[0].x.length, ok * 300);
});

test("40 đề khớp ml/categories.json", () => {
  const cats = JSON.parse(readFileSync(new URL("../../../ml/categories.json", import.meta.url), "utf8")).categories;
  assert.deepEqual(JSON.parse(JSON.stringify(PROMPTS.map((p) => p.id))), cats.map((c) => c.id));
});
