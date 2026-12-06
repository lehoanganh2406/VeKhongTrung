// Gọi ai-service (FastAPI): chấm bức vẽ phía server và lấy nét vẽ cho BOT.

interface AiScore { final_prob: number; first_recognized_ms: number | null; top3: { category: string; prob: number }[]; }

function aiScore(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                 category: string, strokes: Stroke[]): AiScore | null {
    var clean: Stroke[] = [];
    for (var i = 0; i < strokes.length; i++) if (strokes[i].x.length > 0) clean.push(strokes[i]);
    if (clean.length === 0) return { final_prob: 0, first_recognized_ms: null, top3: [] };
    try {
        var res = nk.httpRequest(aiServiceUrl(ctx) + '/score', 'post',
            { 'Content-Type': 'application/json' }, JSON.stringify({ category: category, strokes: clean }), aiTimeout(ctx));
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
            '&difficulty=' + encodeURIComponent(difficulty) +
            '&max_ms=' + Math.round(DRAWING_SEC * 850);   // bot vẽ xong trong 85% thời gian trận
        var res = nk.httpRequest(url, 'get', {}, '', aiTimeout(ctx));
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
                   matchId: string, category: string, strokes: Stroke[], userId?: string): void {
    if (!ctx.env || ctx.env['ARCHIVE_WINNERS'] !== 'true') return;
    try {
        nk.httpRequest(aiServiceUrl(ctx) + '/archive', 'post', { 'Content-Type': 'application/json' },
            JSON.stringify({ match_id: matchId, category: category, strokes: strokes, user_id: userId || null }), aiTimeout(ctx));
    } catch (e) {
        logger.warn('Không lưu được ảnh thắng: %s', '' + e);
    }
}

// ---------------------------------------------------------------------------------- nội bộ: email + xóa file

function internalHeaders(ctx: nkruntime.Context): { [k: string]: string } {
    return { 'Content-Type': 'application/json', 'X-Internal-Token': env(ctx, 'INTERNAL_TOKEN', '') };
}

// Gửi email qua ai-service → SMTP (Mailpit khi dev). Không log nội dung (có mã bí mật).
function sendMail(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                  to: string, subject: string, text: string): boolean {
    try {
        var res = nk.httpRequest(aiServiceUrl(ctx) + '/internal/mail', 'post', internalHeaders(ctx),
            JSON.stringify({ to: to, subject: subject, text: text }), 8000);
        return res.code === 200;
    } catch (e) {
        logger.warn('Lỗi gọi dịch vụ email');
        return false;
    }
}

function deleteUserFiles(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, userId: string): void {
    try {
        nk.httpRequest(aiServiceUrl(ctx) + '/internal/user/' + encodeURIComponent(userId) + '/files', 'delete',
            internalHeaders(ctx), '', aiTimeout(ctx));
    } catch (e) {
        logger.warn('Không xóa được file S3 của %s', userId);
    }
}
