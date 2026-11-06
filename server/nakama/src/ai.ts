// Gọi ai-service (FastAPI): chấm bức vẽ phía server và lấy nét vẽ cho BOT.

interface AiScore { final_prob: number; first_recognized_ms: number | null; top3: { category: string; prob: number }[]; }

function aiScore(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                 category: string, strokes: Stroke[]): AiScore | null {
    var clean: Stroke[] = [];
    for (var i = 0; i < strokes.length; i++) if (strokes[i].x.length > 0) clean.push(strokes[i]);
    if (clean.length === 0) return { final_prob: 0, first_recognized_ms: null, top3: [] };
    try {
        var res = nk.httpRequest(aiServiceUrl(ctx) + '/score', 'post',
            { 'Content-Type': 'application/json' }, JSON.stringify({ category: category, strokes: clean }), AI_TIMEOUT_MS);
        if (res.code !== 200) {
            logger.warn('ai-service /score trả mã %d: %s', res.code, res.body);
            return null;
        }
        return JSON.parse(res.body) as AiScore;
    } catch (e) {
        logger.error('Lỗi gọi ai-service /score: %s', '' + e);
        return null;
    }
}

interface BotDrawing { confidence: number; duration_ms: number; strokes: Stroke[]; }

function aiBotStrokes(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                      category: string, difficulty: string): BotDrawing | null {
    try {
        var url = aiServiceUrl(ctx) + '/bot/strokes?category=' + encodeURIComponent(category) +
            '&difficulty=' + encodeURIComponent(difficulty);
        var res = nk.httpRequest(url, 'get', {}, '', AI_TIMEOUT_MS);
        if (res.code !== 200) {
            logger.warn('ai-service /bot/strokes trả mã %d', res.code);
            return null;
        }
        return JSON.parse(res.body) as BotDrawing;
    } catch (e) {
        logger.error('Lỗi gọi ai-service /bot/strokes: %s', '' + e);
        return null;
    }
}

// Lưu ảnh bức vẽ thắng (tùy chọn, ai-service chỉ upload khi bật S3).
function aiArchive(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                   matchId: string, category: string, strokes: Stroke[]): void {
    if (!ctx.env || ctx.env['ARCHIVE_WINNERS'] !== 'true') return;
    try {
        nk.httpRequest(aiServiceUrl(ctx) + '/archive', 'post', { 'Content-Type': 'application/json' },
            JSON.stringify({ match_id: matchId, category: category, strokes: strokes }), AI_TIMEOUT_MS);
    } catch (e) {
        logger.warn('Không lưu được ảnh thắng: %s', '' + e);
    }
}
