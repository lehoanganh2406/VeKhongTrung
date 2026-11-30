// Hệ thống TÀI KHOẢN: kiểm tra dữ liệu, giới hạn tần suất, hook xác thực (khách / email), hồ sơ, đổi & quên mật khẩu,
// xóa tài khoản. Mật khẩu chỉ lưu dạng bcrypt (bảng users của Nakama); KHÔNG ghi mật khẩu / mã / token vào log.

// ---------------------------------------------------------------------------------- lỗi + kiểm tra (hàm thuần)

function fail(code: number, key: string, message: string): never {
    throw { message: key + ': ' + message, code: code };
}

function normalizeEmail(e: any): string {
    return typeof e === 'string' ? e.replace(/^\s+|\s+$/g, '').toLowerCase() : '';
}

function isValidEmail(e: string): boolean {
    return !!e && e.length <= 254 && /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(e);
}

function validatePassword(p: any): string | null {
    if (typeof p !== 'string' || p.length < PASSWORD_MIN) return 'PASSWORD_SHORT';
    if (p.length > PASSWORD_MAX) return 'PASSWORD_LONG';
    return null;
}

// Bỏ dấu tiếng Việt (để lọc từ ngữ viết không dấu / lách bằng dấu)
var VN_FROM = 'àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ';
var VN_TO = 'aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd';

function foldVietnamese(s: string): string {
    var out = '';
    var low = s.toLowerCase();
    for (var i = 0; i < low.length; i++) {
        var k = VN_FROM.indexOf(low.charAt(i));
        out += k >= 0 ? VN_TO.charAt(k) : low.charAt(i);
    }
    return out;
}

// Từ ngữ không phù hợp: so theo TỪ (sau khi bỏ dấu) cho từ ngắn dễ trùng nghĩa thường, so chuỗi con cho từ dài.
var BAD_TOKENS = ['dm', 'dmm', 'dcm', 'dkm', 'vcl', 'vkl', 'clm', 'cmm', 'dit', 'deo', 'du', 'cut', 'buoi', 'loz', 'lol',
    'ngu', 'oc cho', 'occho', 'chet', 'giet', 'sex', 'fuck', 'shit', 'dick'];
var BAD_ACCENTED = ['cặc', 'lồn', 'buồi', 'đĩ', 'địt', 'đụ', 'đéo', 'dái', 'chó chết'];
var BAD_SUBSTR = ['fuck', 'shit', 'bitch', 'porn', 'pussy', 'nigga', 'nigger', 'asshole', 'dumeo', 'dmm', 'vcl', 'occho'];

function isProfane(name: string): boolean {
    var low = name.toLowerCase();
    for (var i = 0; i < BAD_ACCENTED.length; i++) if (low.indexOf(BAD_ACCENTED[i]) >= 0) return true;
    var folded = foldVietnamese(name);
    var compact = folded.replace(/[^a-z0-9]/g, '');
    for (var j = 0; j < BAD_SUBSTR.length; j++) if (compact.indexOf(BAD_SUBSTR[j]) >= 0) return true;
    var tokens = folded.split(/[^a-z0-9]+/);
    var joined = ' ' + tokens.join(' ') + ' ';
    for (var k = 0; k < BAD_TOKENS.length; k++) {
        if (joined.indexOf(' ' + BAD_TOKENS[k] + ' ') >= 0) return true;
        // Lách bằng dấu chấm/khoảng trắng giữa các chữ ("Đ.M", "v c l"): cả tên gộp lại đúng bằng từ cấm
        if (compact === BAD_TOKENS[k].replace(/ /g, '')) return true;
    }
    return false;
}

function cleanDisplayName(n: any): string {
    return typeof n === 'string' ? n.replace(/\s+/g, ' ').replace(/^\s+|\s+$/g, '') : '';
}

// Tên hiển thị: 3–20 ký tự, chỉ chữ (kể cả tiếng Việt), số, khoảng trắng, _ - .; không tục tĩu. Trả về mã lỗi hoặc null.
function validateDisplayName(n: string): string | null {
    if (n.length < NAME_MIN) return 'NAME_SHORT';
    if (n.length > NAME_MAX) return 'NAME_LONG';
    var folded = foldVietnamese(n);
    if (!/^[a-z0-9 _.\-]+$/.test(folded)) return 'NAME_CHARS';
    if (isProfane(n)) return 'NAME_PROFANE';
    return null;
}

var ERROR_TEXT: { [k: string]: string } = {
    EMAIL_INVALID: 'Email không hợp lệ', PASSWORD_SHORT: 'Mật khẩu cần ít nhất 8 ký tự', PASSWORD_LONG: 'Mật khẩu quá dài',
    NAME_SHORT: 'Tên cần ít nhất 3 ký tự', NAME_LONG: 'Tên tối đa 20 ký tự', NAME_CHARS: 'Tên chỉ gồm chữ, số, khoảng trắng',
    NAME_PROFANE: 'Tên chứa từ không phù hợp', NAME_TAKEN: 'Tên đã có người dùng', AVATAR_INVALID: 'Avatar không hợp lệ',
    PARENT_CONSENT_REQUIRED: 'Cần bố mẹ đồng ý', RATE_LIMITED: 'Thao tác quá nhanh, thử lại sau',
};

function check(code: string | null): void {
    if (code) fail(ERR.INVALID, code, ERROR_TEXT[code] || code);
}

// Cấp độ từ kinh nghiệm: cấp n cần 50·(n−1)² XP → cấp = ⌊√(xp/50)⌋ + 1
function levelFromXp(xp: number): number {
    return Math.floor(Math.sqrt(Math.max(0, xp) / 50)) + 1;
}

// Mã 6 số ngẫu nhiên (đủ ngẫu nhiên nhờ UUID v4 của server)
function makeResetCode(nk: nkruntime.Nakama): string {
    var hex = nk.uuidv4().replace(/-/g, '');
    var n = parseInt(hex.substring(0, 8), 16) % 1000000;
    var s = '' + n;
    while (s.length < 6) s = '0' + s;
    return s;
}

// ---------------------------------------------------------------------------------- giới hạn tần suất

// Đếm số lần trong cửa sổ thời gian (localcache của Nakama, dùng chung mọi VM JS trên node).
// Hệ số nới giới hạn (env RATE_LIMIT_SCALE, mặc định 1) — dev/test nhiều lần từ cùng IP thì đặt lớn hơn.
var rateScale = 1;

function rateLimit(nk: nkruntime.Nakama, kind: string, who: string): void {
    var cfg = RATE_LIMITS[kind];
    if (!cfg || !who) return;
    var max = cfg.max * rateScale;
    var key = 'rl:' + kind + ':' + who;
    var now = Date.now();
    var raw = nk.localcacheGet(key);
    var v = raw ? JSON.parse(raw) : null;
    if (!v || now - v.start > cfg.win * 1000) v = { count: 0, start: now };
    v.count++;
    nk.localcachePut(key, JSON.stringify(v), cfg.win);
    if (v.count > max) fail(ERR.RATE, 'RATE_LIMITED', ERROR_TEXT.RATE_LIMITED);
}

// ---------------------------------------------------------------------------------- truy vấn

function nameTaken(nk: nkruntime.Nakama, name: string, exceptUserId: string): boolean {
    var rows = nk.sqlQuery('SELECT id FROM users WHERE lower(display_name) = lower($1) AND id <> $2 LIMIT 1',
        [name, exceptUserId || SYSTEM_USER_ID]);
    return !!rows && rows.length > 0;
}

function userIdByEmail(nk: nkruntime.Nakama, email: string): string | null {
    var rows = nk.sqlQuery('SELECT id FROM users WHERE email = $1 LIMIT 1', [email]);
    return rows && rows.length > 0 ? '' + rows[0].id : null;
}

function setPassword(nk: nkruntime.Nakama, userId: string, password: string): void {
    nk.sqlExec('UPDATE users SET password = $1, update_time = now() WHERE id = $2', [nk.bcryptHash(password), userId]);
}

// ---------------------------------------------------------------------------------- hồ sơ (storage, chỉ server ghi)

interface Profile {
    displayName: string; avatar: string; xp: number; level: number; rankPoints: number;
    stats: { played: number; won: number; lost: number; draw: number; vsBot: number };
    guest: boolean; createdAt: number; updatedAt: number;
}

function readProfile(nk: nkruntime.Nakama, userId: string): Profile | null {
    var r = nk.storageRead([{ collection: PROFILE_COLLECTION, key: DOC_KEY, userId: userId }]);
    return r && r.length > 0 ? r[0].value as Profile : null;
}

function writeProfile(nk: nkruntime.Nakama, userId: string, p: Profile): void {
    p.level = levelFromXp(p.xp);
    p.updatedAt = Date.now();
    nk.storageWrite([{ collection: PROFILE_COLLECTION, key: DOC_KEY, userId: userId, value: p,
        permissionRead: 1, permissionWrite: 0 }]);
}

function ensureProfile(nk: nkruntime.Nakama, userId: string, guest: boolean): Profile {
    var p = readProfile(nk, userId);
    if (p) return p;
    var acc = nk.accountGetId(userId);
    var u = acc && acc.user;
    p = {
        displayName: (u && u.displayName) || (u && u.username) || 'Bé', avatar: (u && u.avatarUrl) || AVATARS[0],
        xp: 0, level: 1, rankPoints: 0, stats: { played: 0, won: 0, lost: 0, draw: 0, vsBot: 0 },
        guest: guest, createdAt: Date.now(), updatedAt: Date.now(),
    };
    writeProfile(nk, userId, p);
    return p;
}

// Gọi sau mỗi trận (match.ts): cộng XP + thống kê, đồng bộ điểm hạng.
function recordMatchResult(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, result: string,
                           vsBot: boolean, rankAfter: number): void {
    try {
        var p = ensureProfile(nk, userId, false);
        p.stats.played++;
        if (vsBot) p.stats.vsBot++;
        if (result === 'win') { p.stats.won++; p.xp += XP_WIN; }
        else if (result === 'lose') { p.stats.lost++; p.xp += XP_LOSS; }
        else { p.stats.draw++; p.xp += XP_DRAW; }
        p.rankPoints = rankAfter;
        writeProfile(nk, userId, p);
    } catch (e) {
        logger.error('Lỗi cập nhật hồ sơ sau trận: %s', '' + e);
    }
}

function guestName(nk: nkruntime.Nakama, userId: string): string {
    for (var i = 0; i < 6; i++) {
        var hex = nk.uuidv4().replace(/-/g, '');
        var n = parseInt(hex.substring(0, 6), 16);
        var name = 'Bé ' + GUEST_ANIMALS[n % GUEST_ANIMALS.length] + ' ' + (10 + (n >> 4) % 90);
        if (!nameTaken(nk, name, userId)) return name;
    }
    return 'Bé ' + nk.uuidv4().substring(0, 6);
}

// ---------------------------------------------------------------------------------- hook xác thực

function beforeAuthenticateDevice(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                                  data: nkruntime.AuthenticateDeviceRequest): nkruntime.AuthenticateDeviceRequest {
    rateLimit(nk, 'login', ctx.clientIp || '');
    return data;
}

function afterAuthenticateDevice(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                                 data: nkruntime.Session, request: nkruntime.AuthenticateDeviceRequest): void {
    if (!data.created || !ctx.userId) return;
    var name = guestName(nk, ctx.userId);
    nk.accountUpdateId(ctx.userId, null, name, null, null, null, AVATARS[Math.floor(Math.random() * AVATARS.length)], null);
    ensureProfile(nk, ctx.userId, true);
    logger.info('Tạo tài khoản khách %s', ctx.userId);
}

// Đăng ký (create=true) / đăng nhập email: kiểm tra dữ liệu + giới hạn tần suất.
// Đăng ký cần vars.display_name, vars.avatar, vars.parent_ok = "true" (cổng phụ huynh trong app).
function beforeAuthenticateEmail(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                                 data: nkruntime.AuthenticateEmailRequest): nkruntime.AuthenticateEmailRequest {
    var acc = data.account || ({} as nkruntime.AccountEmail);
    var email = normalizeEmail(acc.email);
    if (!isValidEmail(email)) check('EMAIL_INVALID');
    var ip = ctx.clientIp || '';
    var exists = userIdByEmail(nk, email) !== null;
    if (data.create && !exists) {
        check(validatePassword(acc.password));
        var vars = acc.vars || {};
        if (vars['parent_ok'] !== 'true') check('PARENT_CONSENT_REQUIRED');
        var name = cleanDisplayName(vars['display_name']);
        check(validateDisplayName(name));
        if (nameTaken(nk, name, '')) fail(ERR.EXISTS, 'NAME_TAKEN', ERROR_TEXT.NAME_TAKEN);
        if (vars['avatar'] && AVATARS.indexOf(vars['avatar']) < 0) check('AVATAR_INVALID');
        rateLimit(nk, 'register', ip);   // chỉ đếm đăng ký hợp lệ (chặn tạo hàng loạt)
    } else {
        rateLimit(nk, 'login', ip);
        rateLimit(nk, 'loginEmail', email);
    }
    acc.email = email;
    data.account = acc;
    return data;
}

function afterAuthenticateEmail(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                                data: nkruntime.Session, request: nkruntime.AuthenticateEmailRequest): void {
    if (!data.created || !ctx.userId) return;
    var vars = (request.account && request.account.vars) || {};
    var name = cleanDisplayName(vars['display_name']);
    var avatar = AVATARS.indexOf(vars['avatar']) >= 0 ? vars['avatar'] : AVATARS[0];
    nk.accountUpdateId(ctx.userId, null, name, null, null, null, avatar, null);
    ensureProfile(nk, ctx.userId, false);
    logger.info('Đăng ký tài khoản email %s', ctx.userId);
}

// Khách liên kết email (nâng cấp tài khoản, giữ nguyên tiến độ vì cùng user id)
function beforeLinkEmail(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                         data: nkruntime.AccountEmail): nkruntime.AccountEmail {
    rateLimit(nk, 'link', ctx.userId || ctx.clientIp || '');
    var email = normalizeEmail(data.email);
    if (!isValidEmail(email)) check('EMAIL_INVALID');
    check(validatePassword(data.password));
    var vars = data.vars || {};
    if (vars['parent_ok'] !== 'true') check('PARENT_CONSENT_REQUIRED');
    data.email = email;
    return data;
}

function afterLinkEmail(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, data: void,
                        request: nkruntime.AccountEmail): void {
    if (!ctx.userId) return;
    var p = ensureProfile(nk, ctx.userId, false);
    p.guest = false;
    writeProfile(nk, ctx.userId, p);
}

// Đổi tên qua API UpdateAccount cũng phải qua kiểm tra
function beforeUpdateAccount(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama,
                             data: nkruntime.UserUpdateAccount): nkruntime.UserUpdateAccount {
    rateLimit(nk, 'profile', ctx.userId || '');
    if (data.displayName != null) {
        var name = cleanDisplayName(data.displayName);
        check(validateDisplayName(name));
        if (nameTaken(nk, name, ctx.userId || '')) fail(ERR.EXISTS, 'NAME_TAKEN', ERROR_TEXT.NAME_TAKEN);
        data.displayName = name;
    }
    if (data.avatarUrl != null && AVATARS.indexOf(data.avatarUrl) < 0) check('AVATAR_INVALID');
    data.username = null as any;   // không cho tự đổi username
    return data;
}

// ---------------------------------------------------------------------------------- RPC

function parse(payload: string): any {
    if (!payload) return {};
    try { return JSON.parse(payload); } catch (e) { fail(ERR.INVALID, 'BAD_JSON', 'Dữ liệu không hợp lệ'); }
    return {};
}

// Phiên hợp lệ nhưng tài khoản KHÔNG còn trong CSDL (đã xóa, hoặc máy chủ mới với CSDL trống mà app còn giữ phiên cũ ký cùng
// khóa) → trả 401 SESSION_EXPIRED để app đăng xuất và về màn Đăng nhập, thay vì lỗi nội bộ khiến app kẹt "ngoại tuyến".
function requireUser(ctx: nkruntime.Context, nk: nkruntime.Nakama): string {
    if (!ctx.userId) fail(ERR.UNAUTH, 'LOGIN_REQUIRED', 'Cần đăng nhập');
    var exists = false;
    try { exists = !!nk.accountGetId(ctx.userId as string); } catch (e) { exists = false; }
    if (!exists) fail(ERR.UNAUTH, 'SESSION_EXPIRED', 'Tài khoản không còn tồn tại, vui lòng đăng nhập lại');
    return ctx.userId as string;
}

function profileResponse(nk: nkruntime.Nakama, userId: string): any {
    var p = ensureProfile(nk, userId, false);
    var acc = nk.accountGetId(userId);
    p.rankPoints = readRank(nk, userId);
    return {
        userId: userId, displayName: (acc.user && acc.user.displayName) || p.displayName,
        avatar: (acc.user && acc.user.avatarUrl) || p.avatar, email: acc.email || '', guest: !acc.email,
        xp: p.xp, level: levelFromXp(p.xp), nextLevelXp: 50 * levelFromXp(p.xp) * levelFromXp(p.xp),
        rankPoints: p.rankPoints, stats: p.stats, createdAt: p.createdAt,
        linkedGoogle: !!(acc.user && acc.user.googleId), linkedApple: !!(acc.user && acc.user.appleId),
    };
}

function rpcGetProfile(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    return JSON.stringify(profileResponse(nk, requireUser(ctx, nk)));
}

function rpcUpdateProfile(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var userId = requireUser(ctx, nk);
    rateLimit(nk, 'profile', userId);
    var req = parse(payload);
    var name: string | null = null, avatar: string | null = null;
    if (req.display_name != null) {
        name = cleanDisplayName(req.display_name);
        check(validateDisplayName(name));
        if (nameTaken(nk, name, userId)) fail(ERR.EXISTS, 'NAME_TAKEN', ERROR_TEXT.NAME_TAKEN);
    }
    if (req.avatar != null) {
        if (AVATARS.indexOf(req.avatar) < 0) check('AVATAR_INVALID');
        avatar = req.avatar;
    }
    nk.accountUpdateId(userId, null, name, null, null, null, avatar, null);
    var p = ensureProfile(nk, userId, false);
    if (name) p.displayName = name;
    if (avatar) p.avatar = avatar;
    writeProfile(nk, userId, p);
    return JSON.stringify(profileResponse(nk, userId));
}

function rpcChangePassword(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var userId = requireUser(ctx, nk);
    rateLimit(nk, 'changePassword', userId);
    var req = parse(payload);
    var acc = nk.accountGetId(userId);
    if (!acc || !acc.email) fail(ERR.PRECONDITION, 'NO_EMAIL', 'Tài khoản chưa có email');
    var okOld = false;
    try { nk.authenticateEmail(acc.email as string, '' + (req.old_password || ''), undefined, false); okOld = true; } catch (e) { okOld = false; }
    if (!okOld) fail(ERR.DENIED, 'WRONG_PASSWORD', 'Mật khẩu cũ không đúng');
    check(validatePassword(req.new_password));
    setPassword(nk, userId, req.new_password);
    logger.info('Đổi mật khẩu %s', userId);
    return JSON.stringify({ ok: true });
}

// Quên mật khẩu — bước 1: gửi mã 6 số qua email (gọi bằng HTTP key, chưa đăng nhập).
// Luôn trả ok (không tiết lộ email có tồn tại hay không).
function rpcPasswordResetRequest(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var req = parse(payload);
    var email = normalizeEmail(req.email);
    if (!isValidEmail(email)) check('EMAIL_INVALID');
    rateLimit(nk, 'resetRequest', email);
    rateLimit(nk, 'resetRequest', 'ip:' + (ctx.clientIp || ''));
    var userId = userIdByEmail(nk, email);
    if (userId) {
        var code = makeResetCode(nk);
        nk.storageWrite([{ collection: RESET_COLLECTION, key: DOC_KEY, userId: userId, permissionRead: 0, permissionWrite: 0,
            value: { hash: nk.bcryptHash(code), expires: Date.now() + RESET_CODE_TTL_SEC * 1000, attempts: 0 } }]);
        var ok = sendMail(ctx, logger, nk, email, 'Mã đặt lại mật khẩu Lớp Vẽ Của Bé',
            'Mã đặt lại mật khẩu của bạn là: ' + code + '\nMã có hiệu lực trong 15 phút.\n' +
            'Nếu bạn không yêu cầu, hãy bỏ qua thư này.');
        if (!ok) logger.warn('Không gửi được email đặt lại mật khẩu cho %s', userId);
    }
    return JSON.stringify({ sent: true, expiresInSec: RESET_CODE_TTL_SEC });
}

// Quên mật khẩu — bước 2: nhập mã + mật khẩu mới.
function rpcPasswordResetConfirm(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var req = parse(payload);
    var email = normalizeEmail(req.email);
    if (!isValidEmail(email)) check('EMAIL_INVALID');
    rateLimit(nk, 'resetConfirm', email);
    check(validatePassword(req.new_password));
    var userId = userIdByEmail(nk, email);
    var rec: any = null;
    if (userId) {
        var r = nk.storageRead([{ collection: RESET_COLLECTION, key: DOC_KEY, userId: userId }]);
        rec = r && r.length > 0 ? r[0].value : null;
    }
    if (!userId || !rec || rec.expires < Date.now()) fail(ERR.PRECONDITION, 'CODE_EXPIRED', 'Mã đã hết hạn, hãy xin mã mới');
    if (rec.attempts >= RESET_MAX_ATTEMPTS) fail(ERR.RATE, 'CODE_LOCKED', 'Nhập sai quá nhiều lần, hãy xin mã mới');
    var code = typeof req.code === 'string' ? req.code.replace(/\s/g, '') : '';
    if (!/^\d{6}$/.test(code) || !nk.bcryptCompare(rec.hash, code)) {
        rec.attempts++;
        nk.storageWrite([{ collection: RESET_COLLECTION, key: DOC_KEY, userId: userId as string, value: rec,
            permissionRead: 0, permissionWrite: 0 }]);
        fail(ERR.INVALID, 'CODE_INVALID', 'Mã không đúng (còn ' + (RESET_MAX_ATTEMPTS - rec.attempts) + ' lần)');
    }
    setPassword(nk, userId as string, req.new_password);
    nk.storageDelete([{ collection: RESET_COLLECTION, key: DOC_KEY, userId: userId as string }]);
    logger.info('Đặt lại mật khẩu %s', userId);
    return JSON.stringify({ ok: true });
}

// Xóa tài khoản (yêu cầu của App Store): hồ sơ, tiến độ, bức vẽ, lịch sử trận, điểm hạng, ảnh S3, rồi xóa user.
function rpcDeleteAccount(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    var userId = requireUser(ctx, nk);
    var req = parse(payload);
    if (req.confirm !== 'XOA') fail(ERR.PRECONDITION, 'CONFIRM_REQUIRED', 'Cần xác nhận xóa tài khoản');
    var collections = [PROFILE_COLLECTION, PROGRESS_COLLECTION, DRAWINGS_COLLECTION, HISTORY_COLLECTION, RESET_COLLECTION];
    var removed = 0;
    for (var i = 0; i < collections.length; i++) {
        var cursor: string | undefined = undefined;
        do {
            var list = nk.storageList(userId, collections[i], 100, cursor);
            var objs = (list && list.objects) || [];
            if (objs.length > 0) {
                var keys: nkruntime.StorageDeleteRequest[] = [];
                for (var k = 0; k < objs.length; k++) keys.push({ collection: collections[i], key: objs[k].key, userId: userId });
                nk.storageDelete(keys);
                removed += keys.length;
            }
            cursor = list && list.cursor ? list.cursor : undefined;
        } while (cursor);
    }
    try { nk.leaderboardRecordDelete(RANK_LEADERBOARD, userId); } catch (e) { /* chưa có điểm hạng */ }
    deleteUserFiles(ctx, logger, nk, userId);
    nk.accountDeleteId(userId, false);
    logger.info('Xóa tài khoản %s (%d bản ghi)', userId, removed);
    return JSON.stringify({ deleted: true, records: removed });
}

// Cấu hình app (gọi bằng HTTP key trước khi đăng nhập): phiên bản tối thiểu → app cũ hiện màn "Cần cập nhật".
function rpcAppConfig(ctx: nkruntime.Context, logger: nkruntime.Logger, nk: nkruntime.Nakama, payload: string): string {
    return JSON.stringify({
        min_version: env(ctx, 'APP_MIN_VERSION', '1.0.0'),
        latest_version: env(ctx, 'APP_LATEST_VERSION', env(ctx, 'APP_MIN_VERSION', '1.0.0')),
        store_url_android: env(ctx, 'STORE_URL_ANDROID', ''),
        store_url_ios: env(ctx, 'STORE_URL_IOS', ''),
        avatars: AVATARS, server_time: Date.now(),
    });
}

// So sánh phiên bản "1.2.10" > "1.2.9"
function compareVersion(a: string, b: string): number {
    var pa = ('' + a).split('.'), pb = ('' + b).split('.');
    for (var i = 0; i < Math.max(pa.length, pb.length); i++) {
        var x = parseInt(pa[i] || '0', 10) || 0, y = parseInt(pb[i] || '0', 10) || 0;
        if (x !== y) return x < y ? -1 : 1;
    }
    return 0;
}
