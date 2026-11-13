// Điểm vào của module Nakama: đăng ký match handler, matchmaker hook, RPC, leaderboard.

// Matchmaker ghép được 2 người → tạo trận authoritative 1v1.
function matchmakerMatched(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                           matches: nkruntime.MatchmakerResult[]): string | void {
    var users: string[] = [];
    for (var i = 0; i < matches.length; i++) users.push(matches[i].presence.userId);
    return nk.matchCreate(MODULE_NAME, { users: JSON.stringify(users), bot: 'false' });
}

// RPC "find_bot_match": hết 10 giây không tìm thấy người → client gọi để đấu với BOT.
function rpcFindBotMatch(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    if (!ctx.userId) throw Error('Cần đăng nhập');
    var difficulty = 'normal';
    try {
        var p = payload ? JSON.parse(payload) : {};
        if (p.difficulty === 'easy' || p.difficulty === 'normal' || p.difficulty === 'hard') difficulty = p.difficulty;
    } catch (e) { /* bỏ qua payload sai */ }
    // Chọn đề + lấy nét bot MỘT lần ở đây (timeout ngắn); lỗi → bot không vẽ nhưng trận vẫn chạy.
    var prompt = PROMPTS[Math.floor(Math.random() * PROMPTS.length)];
    var drawing = aiBotStrokes(ctx, logger, nk, prompt.id, difficulty);
    if (!drawing) logger.warn('Không lấy được nét bot cho %s — bot sẽ không vẽ', prompt.id);
    var matchId = nk.matchCreate(MODULE_NAME, {
        users: JSON.stringify([ctx.userId]), bot: 'true', difficulty: difficulty, prompt: prompt.id,
        botDrawing: drawing ? JSON.stringify(drawing) : '',
    });
    return JSON.stringify({ match_id: matchId });
}

// RPC "match_history": 20 trận gần nhất của người gọi.
function rpcMatchHistory(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    if (!ctx.userId) throw Error('Cần đăng nhập');
    var list = nk.storageList(ctx.userId, HISTORY_COLLECTION, 20);
    var items: any[] = [];
    var objs = (list && list.objects) || [];
    for (var i = 0; i < objs.length; i++) items.push(objs[i].value);
    items.sort(function (a, b) { return (b.time || 0) - (a.time || 0); });
    return JSON.stringify({ items: items });
}

// RPC "ping": client đo độ trễ mạng (round-trip).
function rpcPing(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    return JSON.stringify({ server_time: Date.now() });
}

function InitModule(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, initializer: nkruntime.Initializer) {
    rateScale = Math.max(1, parseFloat(env(ctx, 'RATE_LIMIT_SCALE', '1')) || 1);
    try {
        nk.leaderboardCreate(RANK_LEADERBOARD, true, nkruntime.SortOrder.DESCENDING, nkruntime.Operator.SET, null, { name: 'Điểm hạng' });
    } catch (e) {
        logger.info('Leaderboard %s đã tồn tại', RANK_LEADERBOARD);
    }
    initializer.registerMatch(MODULE_NAME, {
        matchInit: matchInit,
        matchJoinAttempt: matchJoinAttempt,
        matchJoin: matchJoin,
        matchLeave: matchLeave,
        matchLoop: matchLoop,
        matchTerminate: matchTerminate,
        matchSignal: matchSignal,
    });
    initializer.registerMatchmakerMatched(matchmakerMatched);
    // --- Tài khoản ---
    initializer.registerBeforeAuthenticateDevice(beforeAuthenticateDevice);
    initializer.registerAfterAuthenticateDevice(afterAuthenticateDevice);
    initializer.registerBeforeAuthenticateEmail(beforeAuthenticateEmail);
    initializer.registerAfterAuthenticateEmail(afterAuthenticateEmail);
    initializer.registerBeforeLinkEmail(beforeLinkEmail);
    initializer.registerAfterLinkEmail(afterLinkEmail);
    initializer.registerBeforeUpdateAccount(beforeUpdateAccount);
    initializer.registerRpc('get_profile', rpcGetProfile);
    initializer.registerRpc('update_profile', rpcUpdateProfile);
    initializer.registerRpc('change_password', rpcChangePassword);
    initializer.registerRpc('password_reset_request', rpcPasswordResetRequest);
    initializer.registerRpc('password_reset_confirm', rpcPasswordResetConfirm);
    initializer.registerRpc('delete_account', rpcDeleteAccount);
    initializer.registerRpc('app_config', rpcAppConfig);
    initializer.registerRpc('progress_sync', rpcProgressSync);
    initializer.registerRpc('progress_get', rpcProgressGet);
    initializer.registerRpc('find_bot_match', rpcFindBotMatch);
    initializer.registerRpc('match_history', rpcMatchHistory);
    initializer.registerRpc('ping', rpcPing);
    logger.info('AirDraw: đã nạp module Thách đấu (%s)', MODULE_NAME);
}

// Tham chiếu để trình biên dịch không coi InitModule là không dùng.
!InitModule && InitModule.bind(null);
