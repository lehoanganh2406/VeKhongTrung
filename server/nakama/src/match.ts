// Trận Thách đấu 1v1 do SERVER điều khiển (authoritative):
//   WAITING → COUNTDOWN (3s) → DRAWING (DRAWING_SEC = 40s) → SCORING → RESULT
// - Server giữ đồng hồ, chọn đề ngẫu nhiên, chuyển tiếp nét vẽ giữa 2 người (STROKE_BATCH).
// - Trận có BOT: lấy nét người thật từ ai-service, phát dần theo thời gian của bức vẽ.
// - Hết giờ: gửi nét mỗi bên sang ai-service chấm lại (client KHÔNG quyết định kết quả).
// - Người chơi thoát giữa trận → bên còn lại thắng.

interface PlayerState {
    userId: string;
    username: string;
    displayName: string;
    avatar: string;
    isBot: boolean;
    presence: nkruntime.Presence | null;
    strokes: Stroke[];
    left: boolean;
}

interface DuelState {
    phase: string;
    phaseTicks: number;          // số tick còn lại của pha hiện tại
    tick: number;
    prompt: { id: string; vi: string; emoji: string };
    expected: string[];          // userId người thật được phép vào
    players: { [userId: string]: PlayerState };
    order: string[];
    bot: { userId: string; drawing: BotDrawing | null; cursor: number[] } | null;
    drawingStartTick: number;
    result: any;
    resultSent: boolean;
}

// QUAN TRỌNG: giữa các lần gọi, Nakama (goja) chuyển state thành map của Go. Đọc state.players[id] trả về
// một BẢN SAO bọc, nên gán thuộc tính lồng nhau (p.presence = ..., p.strokes.push(...)) sẽ bị MẤT.
// → Đầu mỗi handler sao state về object JS thuần (JSON), sửa thoải mái rồi trả lại nguyên object.
// Presence sau JSON vẫn đủ userId/sessionId/node/username nên dispatcher dùng được.
function ownState(state: nkruntime.MatchState): DuelState {
    return JSON.parse(JSON.stringify(state)) as DuelState;
}

function findPrompt(id: string | undefined): { id: string; vi: string; emoji: string } | null {
    if (!id) return null;
    for (var i = 0; i < PROMPTS.length; i++) if (PROMPTS[i].id === id) return PROMPTS[i];
    return null;
}

function newPlayer(userId: string, username: string, displayName: string, avatar: string, isBot: boolean): PlayerState {
    return { userId: userId, username: username, displayName: displayName || username, avatar: avatar,
             isBot: isBot, presence: null, strokes: [], left: false };
}

function playerList(state: DuelState): any[] {
    var out: any[] = [];
    for (var i = 0; i < state.order.length; i++) {
        var p = state.players[state.order[i]];
        out.push({ userId: p.userId, name: p.displayName, avatar: p.avatar, isBot: p.isBot });
    }
    return out;
}

function broadcastState(dispatcher: nkruntime.MatchDispatcher, state: DuelState): void {
    dispatcher.broadcastMessage(OpCode.STATE, JSON.stringify({
        phase: state.phase,
        remainingMs: Math.max(0, state.phaseTicks) * 1000 / TICK_RATE,
        prompt: state.phase === Phase.WAITING ? null : state.prompt,
        players: playerList(state),
    }));
}

// Mọi lần đổi pha đều ghi log kèm số tick (để kiểm tra trận không bị kẹt).
var phaseLogger: nkruntime.Logger | null = null;

function enterPhase(state: DuelState, phase: string, seconds: number): void {
    if (phaseLogger && state.phase !== phase)
        phaseLogger.info('Trận đổi pha %s → %s ở tick %d (%d s)', state.phase, phase, state.tick, seconds);
    state.phase = phase;
    state.phaseTicks = Math.round(seconds * TICK_RATE);
}

function humans(state: DuelState): PlayerState[] {
    var out: PlayerState[] = [];
    for (var i = 0; i < state.order.length; i++) {
        var p = state.players[state.order[i]];
        if (!p.isBot) out.push(p);
    }
    return out;
}

// ---------------------------------------------------------------------------------- vòng đời trận

function matchInit(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                   params: { [key: string]: string }): { state: nkruntime.MatchState; tickRate: number; label: string } {
    var prompt = findPrompt(params['prompt']) || PROMPTS[Math.floor(Math.random() * PROMPTS.length)];
    var expected: string[] = params['users'] ? JSON.parse(params['users']) : [];
    var state: DuelState = {
        phase: Phase.WAITING, phaseTicks: WAIT_TIMEOUT_SEC * TICK_RATE, tick: 0, prompt: prompt,
        expected: expected, players: {}, order: [], bot: null, drawingStartTick: 0, result: null, resultSent: false,
    };
    var withBot = params['bot'] === 'true';
    if (withBot) {
        // Bot hiển thị như người chơi thật (tên + avatar ngẫu nhiên); isBot chỉ để thống kê.
        var botId = 'bot-' + nk.uuidv4();
        var name = BOT_NAMES[Math.floor(Math.random() * BOT_NAMES.length)];
        var avatar = BOT_AVATARS[Math.floor(Math.random() * BOT_AVATARS.length)];
        state.players[botId] = newPlayer(botId, name, name, avatar, true);
        state.order.push(botId);
        // Nét bot đã được lấy MỘT lần trong RPC find_bot_match (trước khi tạo trận) → matchInit/matchLoop
        // không gọi HTTP. Đề do RPC chọn để khớp với nét bot.
        var drawing: BotDrawing | null = null;
        try { drawing = params['botDrawing'] ? JSON.parse(params['botDrawing']) as BotDrawing : null; }
        catch (e) { logger.warn('botDrawing hỏng: %s', '' + e); }
        state.bot = { userId: botId, drawing: drawing, cursor: [] };
        if (!drawing) logger.warn('Không lấy được nét bot cho %s — bot sẽ không vẽ', prompt.id);
    }
    logger.info('Tạo trận Thách đấu: đề=%s, bot=%s, người=%s', prompt.id, '' + withBot, JSON.stringify(expected));
    return { state: state, tickRate: TICK_RATE, label: JSON.stringify({ mode: MODULE_NAME, bot: withBot }) };
}

function matchJoinAttempt(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                          dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState,
                          presence: nkruntime.Presence, metadata: { [key: string]: any }) {
    var s = ownState(state);
    var existing = s.players[presence.userId];
    // Cho phép người đã có trong trận vào lại (mất kết nối) trừ khi đã thoát hẳn
    if (existing && !existing.isBot) return { state: s, accept: !existing.left };
    if (s.phase !== Phase.WAITING) return { state: s, accept: false, rejectMessage: 'Trận đã bắt đầu' };
    if (s.expected.length > 0 && s.expected.indexOf(presence.userId) < 0)
        return { state: s, accept: false, rejectMessage: 'Không thuộc trận này' };
    if (humans(s).length >= (s.bot ? 1 : 2)) return { state: s, accept: false, rejectMessage: 'Trận đã đủ người' };
    return { state: s, accept: true };
}

function matchJoin(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                   dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState,
                   presences: nkruntime.Presence[]) {
    var s = ownState(state);
    for (var i = 0; i < presences.length; i++) {
        var pr = presences[i];
        var p = s.players[pr.userId];
        if (!p) {
            // Lỗi đọc tài khoản KHÔNG được làm hỏng matchJoin (nếu không presence sẽ không bao giờ được ghi nhận)
            var display = pr.username, avatar = 'cat';
            try {
                var account = nk.accountGetId(pr.userId);
                if (account && account.user) {
                    display = account.user.displayName || pr.username;
                    avatar = account.user.avatarUrl || 'cat';
                }
            } catch (e) {
                logger.warn('Không đọc được tài khoản %s: %s', pr.userId, '' + e);
            }
            p = newPlayer(pr.userId, pr.username, display, avatar, false);
            s.players[pr.userId] = p;
            s.order.push(pr.userId);
        }
        p.presence = pr;
        // Người vào lại giữa trận: gửi lại toàn bộ nét của đối thủ
        if (s.phase === Phase.DRAWING) resendOpponentStrokes(dispatcher, s, p);
        logger.info('Người chơi %s vào trận ở tick %d (pha %s)', p.displayName, tick, s.phase);
    }
    // Đủ người thì chuyển COUNTDOWN NGAY, không chờ tick sau
    tryStartCountdown(logger, dispatcher, s);
    broadcastState(dispatcher, s);
    return { state: s };
}

function resendOpponentStrokes(dispatcher: nkruntime.MatchDispatcher, s: DuelState, to: PlayerState): void {
    if (!to.presence) return;
    for (var i = 0; i < s.order.length; i++) {
        var other = s.players[s.order[i]];
        if (other.userId === to.userId) continue;
        for (var k = 0; k < other.strokes.length; k++) {
            var st = other.strokes[k], p: number[] = [];
            for (var j = 0; j < st.x.length; j++) p.push(st.x[j], st.y[j], st.t[j]);
            if (p.length > 0) dispatcher.broadcastMessage(OpCode.STROKE_BATCH, JSON.stringify({ u: other.userId, s: k, p: p }), [to.presence]);
        }
    }
}

function matchLeave(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                    dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState,
                    presences: nkruntime.Presence[]) {
    var s = ownState(state);
    for (var i = 0; i < presences.length; i++) {
        var p = s.players[presences[i].userId];
        if (!p) continue;
        p.presence = null;
        p.left = true;
        // Thoát giữa trận → bên còn lại thắng
        if (s.phase === Phase.COUNTDOWN || s.phase === Phase.DRAWING) {
            var winner: PlayerState | null = null;
            for (var k = 0; k < s.order.length; k++) {
                var o = s.players[s.order[k]];
                if (o.userId !== p.userId && !o.left) winner = o;
            }
            finishMatch(ctx, logger, nk, dispatcher, s, winner ? winner.userId : null, 'opponent_left', {});
        }
    }
    return { state: s };
}

function matchLoop(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                   dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState,
                   messages: nkruntime.MatchMessage[]) {
    var t0 = Date.now();
    var s = ownState(state);
    phaseLogger = logger;
    s.tick = tick;
    s.phaseTicks--;
    var out = matchStep(ctx, logger, nk, dispatcher, tick, s, messages);
    var dt = Date.now() - t0;
    if (dt > 1000 / TICK_RATE) logger.warn('Tick %d chậm: %d ms (pha %s)', tick, dt, s.phase);
    return out;
}

// Đủ 2 người (hoặc 1 người + bot) có presence → vào COUNTDOWN, không chờ thêm tín hiệu nào khác.
function tryStartCountdown(logger: nkruntime.Logger, dispatcher: nkruntime.MatchDispatcher, s: DuelState): boolean {
    if (s.phase !== Phase.WAITING) return false;
    var needed = s.bot ? 1 : 2;
    var present = 0, hs = humans(s);
    for (var h = 0; h < hs.length; h++) if (hs[h].presence) present++;
    if (present < needed) return false;
    phaseLogger = logger;
    enterPhase(s, Phase.COUNTDOWN, COUNTDOWN_SEC);
    broadcastState(dispatcher, s);
    return true;
}

function matchStep(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                   dispatcher: nkruntime.MatchDispatcher, tick: number, s: DuelState,
                   messages: nkruntime.MatchMessage[]): { state: nkruntime.MatchState } | null {

    for (var i = 0; i < messages.length; i++) handleMessage(dispatcher, s, messages[i], logger);

    switch (s.phase) {
        case Phase.WAITING: {
            if (tryStartCountdown(logger, dispatcher, s)) break;
            if (s.phaseTicks <= 0) {
                logger.info('Hết thời gian chờ người chơi — đóng trận');
                return null;
            }
            break;
        }
        case Phase.COUNTDOWN:
            if (s.phaseTicks <= 0) {
                enterPhase(s, Phase.DRAWING, DRAWING_SEC);
                s.drawingStartTick = tick;
                broadcastState(dispatcher, s);
            } else if (s.phaseTicks % TICK_RATE === 0) broadcastState(dispatcher, s);
            break;
        case Phase.DRAWING:
            playBot(dispatcher, s, tick);
            if (s.phaseTicks % TICK_RATE === 0) broadcastState(dispatcher, s);   // đồng bộ đồng hồ mỗi giây
            if (s.phaseTicks <= 0) {
                enterPhase(s, Phase.SCORING, 0);
                broadcastState(dispatcher, s);
                scoreMatch(ctx, logger, nk, dispatcher, s);
            }
            break;
        case Phase.RESULT:
            if (s.phaseTicks <= 0) { logger.info('Đóng trận ở tick %d', tick); return null; }
            break;
    }
    // Không còn người thật nào → đóng trận
    var anyone = false, all = humans(s);
    for (var a = 0; a < all.length; a++) if (all[a].presence) anyone = true;
    if (!anyone && s.phase !== Phase.WAITING && tick > 5) return null;
    return { state: s };
}

function handleMessage(dispatcher: nkruntime.MatchDispatcher, s: DuelState, m: nkruntime.MatchMessage, logger: nkruntime.Logger): void {
    var p = s.players[m.sender.userId];
    if (!p || p.isBot || s.phase !== Phase.DRAWING) return;
    var data = nkDataToString(m.data);
    if (m.opCode === OpCode.STROKE_BATCH) {
        var batch = parseStrokeBatch(data);
        if (!batch || !appendBatch(p.strokes, batch)) {
            logger.warn('Bỏ lô nét không hợp lệ từ %s', p.userId);
            return;
        }
        relay(dispatcher, s, p.userId, JSON.stringify({ u: p.userId, s: batch.s, p: batch.p }), OpCode.STROKE_BATCH);
    } else if (m.opCode === OpCode.CLEAR) {
        p.strokes = [];
        relay(dispatcher, s, p.userId, JSON.stringify({ u: p.userId }), OpCode.CLEAR);
    }
}

function nkDataToString(data: ArrayBuffer | string): string {
    if (typeof data === 'string') return data;
    if (data.byteLength > MAX_MESSAGE_BYTES) return '';
    // nk.binaryToString không có trong mọi phiên bản → tự giải mã UTF-8 đơn giản (dữ liệu là JSON ASCII)
    var bytes = new Uint8Array(data), out = '';
    for (var i = 0; i < bytes.length; i++) out += String.fromCharCode(bytes[i]);
    return out;
}

function relay(dispatcher: nkruntime.MatchDispatcher, s: DuelState, fromUserId: string, payload: string, op: number): void {
    var targets: nkruntime.Presence[] = [];
    for (var i = 0; i < s.order.length; i++) {
        var o = s.players[s.order[i]];
        if (o.userId !== fromUserId && o.presence) targets.push(o.presence);
    }
    if (targets.length > 0) dispatcher.broadcastMessage(op, payload, targets);
}

// Bot "vẽ dần": mỗi tick gửi các điểm có thời gian ≤ thời gian đã trôi qua của pha vẽ.
function playBot(dispatcher: nkruntime.MatchDispatcher, s: DuelState, tick: number): void {
    if (!s.bot || !s.bot.drawing) return;
    var elapsedMs = (tick - s.drawingStartTick) * 1000 / TICK_RATE;
    var bp = s.players[s.bot.userId];
    var src = s.bot.drawing.strokes;
    for (var k = 0; k < src.length; k++) {
        var from = s.bot.cursor[k] || 0, to = from;
        while (to < src[k].t.length && src[k].t[to] <= elapsedMs) to++;
        if (to === from) continue;
        var p: number[] = [];
        for (var j = from; j < to; j++) p.push(src[k].x[j], src[k].y[j], src[k].t[j]);
        s.bot.cursor[k] = to;
        appendBatch(bp.strokes, { s: k, p: p });
        relay(dispatcher, s, bp.userId, JSON.stringify({ u: bp.userId, s: k, p: p }), OpCode.STROKE_BATCH);
    }
}

// ---------------------------------------------------------------------------------- chấm điểm

function scoreMatch(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                    dispatcher: nkruntime.MatchDispatcher, s: DuelState): void {
    var scores: { [userId: string]: AiScore | null } = {};
    var failed = false;
    for (var i = 0; i < s.order.length; i++) {
        var p = s.players[s.order[i]];
        scores[p.userId] = aiScore(ctx, logger, nk, s.prompt.id, p.strokes);
        if (!scores[p.userId]) failed = true;
    }
    if (failed) {
        finishMatch(ctx, logger, nk, dispatcher, s, null, 'ai_unavailable', scores);
        return;
    }
    var a = s.players[s.order[0]], b = s.players[s.order[1]];
    var winnerId = decideWinner(a.userId, scores[a.userId]!, b.userId, scores[b.userId]!);
    finishMatch(ctx, logger, nk, dispatcher, s, winnerId, winnerId ? 'ai' : 'draw', scores);
}

// Luật thắng: AI nhận đúng đề SỚM hơn thắng; cùng nhận ra gần như cùng lúc hoặc không ai được nhận
// thì so confidence đúng đề lúc hết giờ; chênh rất nhỏ → hòa.
function decideWinner(idA: string, a: AiScore, idB: string, b: AiScore): string | null {
    var ra = a.first_recognized_ms, rb = b.first_recognized_ms;
    if (ra !== null && rb === null) return idA;
    if (rb !== null && ra === null) return idB;
    if (ra !== null && rb !== null && Math.abs(ra - rb) > RECOGNIZE_TIE_MS) return ra < rb ? idA : idB;
    if (Math.abs(a.final_prob - b.final_prob) < PROB_TIE) return null;
    return a.final_prob > b.final_prob ? idA : idB;
}

function finishMatch(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                     dispatcher: nkruntime.MatchDispatcher, s: DuelState, winnerId: string | null, reason: string,
                     scores: { [userId: string]: AiScore | null }): void {
    if (s.resultSent) return;
    s.resultSent = true;
    var players: any[] = [];
    var withBot = !!s.bot;
    for (var i = 0; i < s.order.length; i++) {
        var p = s.players[s.order[i]];
        var sc = scores[p.userId];
        var delta = 0, rank = { before: 0, after: 0 };
        if (!p.isBot && reason !== 'ai_unavailable') {
            delta = winnerId === null ? 0 : (winnerId === p.userId ? RANK_WIN : RANK_LOSS);
            rank = applyRank(nk, logger, p.userId, p.displayName || p.username, delta);   // bảng xếp hạng hiện tên tài khoản
        }
        players.push({
            userId: p.userId, name: p.displayName, avatar: p.avatar, isBot: p.isBot,
            firstRecognizedMs: sc ? sc.first_recognized_ms : null, finalProb: sc ? sc.final_prob : 0,
            top3: sc ? sc.top3 : [], rankBefore: rank.before, rankAfter: rank.after, delta: delta,
            strokes: p.strokes,
        });
    }
    s.result = { matchId: ctx.matchId, prompt: s.prompt, winner: winnerId, draw: winnerId === null,
                 reason: reason, withBot: withBot, players: players };
    enterPhase(s, Phase.RESULT, RESULT_LINGER_SEC);
    dispatcher.broadcastMessage(OpCode.RESULT, JSON.stringify(s.result));
    broadcastState(dispatcher, s);

    // Lịch sử trận cho từng người thật (không lưu nét để gọn)
    for (var k = 0; k < players.length; k++) {
        if (players[k].isBot) continue;
        var opp = players[1 - k] || null;
        recordMatchResult(nk, logger, players[k].userId,
            winnerId === null ? 'draw' : (winnerId === players[k].userId ? 'win' : 'lose'), withBot, players[k].rankAfter);
        saveHistory(nk, logger, players[k].userId, ctx.matchId || "", {
            time: Date.now(), prompt: s.prompt.id, promptVi: s.prompt.vi,
            result: winnerId === null ? 'draw' : (winnerId === players[k].userId ? 'win' : 'lose'),
            reason: reason, opponent: opp ? opp.name : '', opponentIsBot: opp ? opp.isBot : false,
            myRecognizedMs: players[k].firstRecognizedMs, myProb: players[k].finalProb,
            delta: players[k].delta, rankAfter: players[k].rankAfter,
        });
    }
    if (winnerId) {
        var w = s.players[winnerId];
        if (w) aiArchive(ctx, logger, nk, ctx.matchId || "", s.prompt.id, w.strokes, w.isBot ? undefined : w.userId);
    }
    logger.info('Kết thúc trận %s: thắng=%s, lý do=%s', ctx.matchId, '' + winnerId, reason);
}

function matchTerminate(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                        dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState, graceSeconds: number) {
    return { state: state };
}

function matchSignal(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                     dispatcher: nkruntime.MatchDispatcher, tick: number, state: nkruntime.MatchState, data: string) {
    return { state: state, data: JSON.stringify({ phase: (state as DuelState).phase }) };
}
