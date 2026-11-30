// Đồng bộ TIẾN ĐỘ (offline-first): client gửi bản cục bộ, server gộp với bản đã lưu và trả bản gộp.
// - Sao từng màn: lấy giá trị CAO NHẤT; sticker: hợp; bộ sưu tập: theo id, bản có updatedAt mới hơn thắng
//   (xóa = bia mộ deleted:true, cũng theo updatedAt). version = max(server, client) + 1.
// - Nét của bức vẽ lưu riêng (collection "drawings", key = id); client gửi kèm nét của bức mới, server trả nét
//   các bức client chưa có (knownDrawingIds).

interface DrawingMeta { id: string; title: string; source: string; note: string; createdAt: number; updatedAt: number; deleted?: boolean; }
interface ProgressDoc { version: number; stars: { [levelId: string]: number }; stickers: string[]; collection: DrawingMeta[]; updatedAt: number; }

function emptyProgress(): ProgressDoc {
    return { version: 0, stars: {}, stickers: [], collection: [], updatedAt: 0 };
}

function sanitizeProgress(c: any): ProgressDoc {
    var out = emptyProgress();
    if (!c || typeof c !== 'object') return out;
    out.version = typeof c.version === 'number' && isFinite(c.version) ? Math.max(0, Math.floor(c.version)) : 0;
    if (c.stars && typeof c.stars === 'object') {
        var n = 0;
        for (var k in c.stars) {
            if (!c.stars.hasOwnProperty(k) || k.length > 64 || ++n > 2000) continue;
            var v = c.stars[k];
            if (typeof v === 'number' && isFinite(v)) out.stars[k] = Math.max(0, Math.min(3, Math.floor(v)));
        }
    }
    if (Array.isArray(c.stickers))
        for (var i = 0; i < c.stickers.length && i < 200; i++)
            if (typeof c.stickers[i] === 'string' && c.stickers[i].length <= 64 && out.stickers.indexOf(c.stickers[i]) < 0)
                out.stickers.push(c.stickers[i]);
    if (Array.isArray(c.collection))
        for (var j = 0; j < c.collection.length && j < MAX_DRAWINGS * 2; j++) {
            var d = c.collection[j];
            if (!d || typeof d.id !== 'string' || d.id.length > 64) continue;
            out.collection.push({ id: d.id, title: ('' + (d.title || '')).substring(0, 60), source: ('' + (d.source || '')).substring(0, 20),
                note: ('' + (d.note || '')).substring(0, 120), createdAt: +d.createdAt || 0, updatedAt: +d.updatedAt || 0,
                deleted: d.deleted === true });
        }
    return out;
}

// Hàm thuần (unit test): gộp hai bản tiến độ.
function mergeProgress(server: ProgressDoc, client: ProgressDoc): ProgressDoc {
    var m = emptyProgress();
    var k: string;
    for (k in server.stars) if (server.stars.hasOwnProperty(k)) m.stars[k] = server.stars[k];
    for (k in client.stars) if (client.stars.hasOwnProperty(k)) m.stars[k] = Math.max(m.stars[k] || 0, client.stars[k]);
    var all = server.stickers.concat(client.stickers);
    for (var i = 0; i < all.length; i++) if (m.stickers.indexOf(all[i]) < 0) m.stickers.push(all[i]);
    var byId: { [id: string]: DrawingMeta } = {};
    var order: string[] = [];
    var lists = [server.collection, client.collection];
    for (var l = 0; l < 2; l++)
        for (var j = 0; j < lists[l].length; j++) {
            var d = lists[l][j], cur = byId[d.id];
            if (!cur) order.push(d.id);
            if (!cur || d.updatedAt > cur.updatedAt) byId[d.id] = d;
        }
    for (var o = 0; o < order.length; o++) m.collection.push(byId[order[o]]);
    // Giữ tối đa MAX_DRAWINGS bức còn sống (mới nhất) + bia mộ
    var alive = m.collection.filter(function (x) { return !x.deleted; });
    if (alive.length > MAX_DRAWINGS) {
        alive.sort(function (a, b) { return b.updatedAt - a.updatedAt; });
        var keep: { [id: string]: boolean } = {};
        for (var a = 0; a < MAX_DRAWINGS; a++) keep[alive[a].id] = true;
        m.collection = m.collection.filter(function (x) { return x.deleted || keep[x.id]; });
    }
    m.version = Math.max(server.version, client.version) + 1;
    m.updatedAt = Date.now();
    return m;
}

function validStrokes(s: any): boolean {
    if (!Array.isArray(s) || s.length > MAX_STROKES_PER_PLAYER) return false;
    var total = 0;
    for (var i = 0; i < s.length; i++) {
        var st = s[i];
        if (!st || !Array.isArray(st.x) || !Array.isArray(st.y) || st.x.length !== st.y.length) return false;
        total += st.x.length;
        for (var j = 0; j < st.x.length; j++)
            if (typeof st.x[j] !== 'number' || typeof st.y[j] !== 'number' || !isFinite(st.x[j]) || !isFinite(st.y[j])) return false;
    }
    return total <= MAX_DRAWING_POINTS;
}

function readProgress(nk: nkruntime.Nakama, userId: string): ProgressDoc {
    var r = nk.storageRead([{ collection: PROGRESS_COLLECTION, key: DOC_KEY, userId: userId }]);
    return r && r.length > 0 ? sanitizeProgress(r[0].value) : emptyProgress();
}

function rpcProgressSync(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var userId = requireUser(ctx, nk);
    rateLimit(nk, 'profile', userId);
    if (payload && payload.length > 1500000) fail(ERR.INVALID, 'TOO_LARGE', 'Dữ liệu quá lớn');
    var req = parse(payload);
    var server = readProgress(nk, userId);
    var merged = mergeProgress(server, sanitizeProgress(req));
    // Nét của các bức client gửi lên (bức mới / sửa)
    var writes: nkruntime.StorageWriteRequest[] = [];
    var drawings = req.drawings && typeof req.drawings === 'object' ? req.drawings : {};
    var alive: { [id: string]: boolean } = {};
    for (var i = 0; i < merged.collection.length; i++) if (!merged.collection[i].deleted) alive[merged.collection[i].id] = true;
    for (var id in drawings)
        if (drawings.hasOwnProperty(id) && alive[id] && validStrokes(drawings[id]))
            writes.push({ collection: DRAWINGS_COLLECTION, key: id, userId: userId, value: { strokes: drawings[id] },
                permissionRead: 1, permissionWrite: 0 });
    writes.push({ collection: PROGRESS_COLLECTION, key: DOC_KEY, userId: userId, value: merged, permissionRead: 1, permissionWrite: 0 });
    nk.storageWrite(writes);
    // Xóa nét của bức đã bị xóa
    var dels: nkruntime.StorageDeleteRequest[] = [];
    for (var d = 0; d < merged.collection.length; d++)
        if (merged.collection[d].deleted) dels.push({ collection: DRAWINGS_COLLECTION, key: merged.collection[d].id, userId: userId });
    if (dels.length > 0) nk.storageDelete(dels);
    // Trả nét các bức client chưa có
    var known: { [id: string]: boolean } = {};
    if (Array.isArray(req.knownDrawingIds)) for (var q = 0; q < req.knownDrawingIds.length; q++) known[req.knownDrawingIds[q]] = true;
    var need: nkruntime.StorageReadRequest[] = [];
    for (var a in alive) if (alive.hasOwnProperty(a) && !known[a] && !drawings[a]) need.push({ collection: DRAWINGS_COLLECTION, key: a, userId: userId });
    var out: { [id: string]: any } = {};
    if (need.length > 0) {
        var got = nk.storageRead(need);
        for (var g = 0; g < got.length; g++) out[got[g].key] = (got[g].value as any).strokes;
    }
    return JSON.stringify({ progress: merged, drawings: out });
}

function rpcProgressGet(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    return JSON.stringify({ progress: readProgress(nk, requireUser(ctx, nk)) });
}
