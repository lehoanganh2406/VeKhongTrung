// Kiểm tra dữ liệu client gửi lên: đúng định dạng, không quá lớn, số hữu hạn.

interface Stroke { x: number[]; y: number[]; t: number[]; }

// Lô điểm: { s: chỉ số nét, p: [x0, y0, t0, x1, y1, t1, ...] }
interface StrokeBatch { s: number; p: number[]; }

function parseStrokeBatch(data: string): StrokeBatch | null {
    if (!data || data.length > MAX_MESSAGE_BYTES) return null;
    var obj: any;
    try { obj = JSON.parse(data); } catch (e) { return null; }
    if (!obj || typeof obj !== 'object') return null;
    var s = obj.s, p = obj.p;
    if (typeof s !== 'number' || s % 1 !== 0 || s < 0 || s >= MAX_STROKES_PER_PLAYER) return null;
    if (!Array.isArray(p) || p.length === 0 || p.length % 3 !== 0 || p.length / 3 > MAX_POINTS_PER_BATCH) return null;
    for (var i = 0; i < p.length; i++) {
        var v = p[i];
        if (typeof v !== 'number' || !isFinite(v) || Math.abs(v) > COORD_LIMIT) return null;
    }
    return { s: s, p: p };
}

function countPoints(strokes: Stroke[]): number {
    var n = 0;
    for (var i = 0; i < strokes.length; i++) n += strokes[i].x.length;
    return n;
}

// Thêm lô vào danh sách nét của người chơi; trả về false nếu vượt giới hạn.
function appendBatch(strokes: Stroke[], batch: StrokeBatch): boolean {
    if (countPoints(strokes) + batch.p.length / 3 > MAX_POINTS_PER_PLAYER) return false;
    while (strokes.length <= batch.s) {
        if (strokes.length >= MAX_STROKES_PER_PLAYER) return false;
        strokes.push({ x: [], y: [], t: [] });
    }
    var st = strokes[batch.s];
    for (var i = 0; i < batch.p.length; i += 3) {
        st.x.push(batch.p[i]);
        st.y.push(batch.p[i + 1]);
        st.t.push(batch.p[i + 2]);
    }
    return true;
}
