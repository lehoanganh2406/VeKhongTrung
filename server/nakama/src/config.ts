// Cấu hình chung của module Thách đấu (đọc từ biến môi trường Nakama: --runtime.env KEY=VALUE).
// Nakama JS runtime (goja) không có import/export: các file được tsc ghép thành một build/index.js.

const MODULE_NAME = 'drawduel';
const TICK_RATE = 10;                       // 10 tick/giây → 100 ms/tick
const WAIT_TIMEOUT_SEC = 15;               // chờ đủ người
const COUNTDOWN_SEC = 3;
/** Thời gian vẽ mỗi trận (giây) — vẽ bằng cử chỉ tay chậm hơn chuột/cảm ứng. */
const DRAWING_SEC = 40;
// Timeout MẶC ĐỊNH mọi lời gọi HTTP tới ai-service (lỗi → kết quả dự phòng, không treo trận).
// Đổi bằng --runtime.env AI_TIMEOUT_MS=... (máy chủ cloud CPU yếu cần lâu hơn) — xem aiTimeout().
const AI_TIMEOUT_MS = 2500;
const RESULT_LINGER_SEC = 8;               // giữ trận sau khi gửi kết quả để client nhận
const RANK_LEADERBOARD = 'rank_points';
const RANK_WIN = 25;
const RANK_LOSS = -10;
const HISTORY_COLLECTION = 'match_history';

// Giới hạn chống dữ liệu sai/quá lớn
const MAX_MESSAGE_BYTES = 16 * 1024;
const MAX_POINTS_PER_BATCH = 400;
const MAX_POINTS_PER_PLAYER = 6000;
const MAX_STROKES_PER_PLAYER = 200;
const COORD_LIMIT = 100000;

// Luật thắng thua
const RECOGNIZE_TIE_MS = 300;              // hai bên nhận ra cách nhau ≤ 300 ms → so confidence
const PROB_TIE = 0.03;                     // chênh confidence nhỏ hơn → hòa

const OpCode = {
    STATE: 1,          // server → client: pha, thời gian còn lại, đề, người chơi
    STROKE_BATCH: 2,   // client ⇄ server: lô điểm nét vẽ (~100 ms/lô)
    RESULT: 3,         // server → client: kết quả do server chấm
    CLEAR: 4,          // client → server: bé xóa bảng vẽ (server xóa nét, báo đối thủ)
};

const Phase = {
    WAITING: 'WAITING',
    COUNTDOWN: 'COUNTDOWN',
    DRAWING: 'DRAWING',
    SCORING: 'SCORING',
    RESULT: 'RESULT',
};

// Đề bài (khớp ml/categories.json; emoji chỉ để hiển thị)
const PROMPTS: { id: string; vi: string; emoji: string }[] = [
    { id: 'cat', vi: 'con mèo', emoji: '🐱' }, { id: 'dog', vi: 'con chó', emoji: '🐶' },
    { id: 'fish', vi: 'con cá', emoji: '🐟' }, { id: 'bird', vi: 'con chim', emoji: '🐦' },
    { id: 'rabbit', vi: 'con thỏ', emoji: '🐰' }, { id: 'sea_turtle', vi: 'con rùa', emoji: '🐢' },
    { id: 'snail', vi: 'ốc sên', emoji: '🐌' }, { id: 'butterfly', vi: 'con bướm', emoji: '🦋' },
    { id: 'house', vi: 'ngôi nhà', emoji: '🏠' }, { id: 'tree', vi: 'cái cây', emoji: '🌳' },
    { id: 'sun', vi: 'mặt trời', emoji: '☀️' }, { id: 'car', vi: 'ô tô', emoji: '🚗' },
    { id: 'sailboat', vi: 'thuyền buồm', emoji: '⛵' }, { id: 'flower', vi: 'bông hoa', emoji: '🌸' },
    { id: 'apple', vi: 'quả táo', emoji: '🍎' }, { id: 'umbrella', vi: 'cái ô', emoji: '☂️' },
    { id: 'star', vi: 'ngôi sao', emoji: '⭐' }, { id: 'cloud', vi: 'đám mây', emoji: '☁️' },
    { id: 'moon', vi: 'mặt trăng', emoji: '🌙' }, { id: 'banana', vi: 'quả chuối', emoji: '🍌' },
    { id: 'bicycle', vi: 'xe đạp', emoji: '🚲' }, { id: 'birthday_cake', vi: 'bánh sinh nhật', emoji: '🎂' },
    { id: 'carrot', vi: 'củ cà rốt', emoji: '🥕' }, { id: 'clock', vi: 'đồng hồ', emoji: '⏰' },
    { id: 'cup', vi: 'cái cốc', emoji: '☕' }, { id: 'duck', vi: 'con vịt', emoji: '🦆' },
    { id: 'elephant', vi: 'con voi', emoji: '🐘' }, { id: 'eye', vi: 'con mắt', emoji: '👁️' },
    { id: 'giraffe', vi: 'hươu cao cổ', emoji: '🦒' }, { id: 'hat', vi: 'cái mũ', emoji: '🎩' },
    { id: 'ice_cream', vi: 'que kem', emoji: '🍦' }, { id: 'key', vi: 'chìa khóa', emoji: '🔑' },
    { id: 'ladder', vi: 'cái thang', emoji: '🪜' }, { id: 'lion', vi: 'sư tử', emoji: '🦁' },
    { id: 'mushroom', vi: 'cây nấm', emoji: '🍄' }, { id: 'pig', vi: 'con heo', emoji: '🐷' },
    { id: 'rainbow', vi: 'cầu vồng', emoji: '🌈' }, { id: 'snake', vi: 'con rắn', emoji: '🐍' },
    { id: 'spider', vi: 'con nhện', emoji: '🕷️' }, { id: 'strawberry', vi: 'quả dâu tây', emoji: '🍓' },
];

const BOT_NAMES = ['Bông', 'Mít', 'Bi', 'Su Su', 'Cún', 'Bắp', 'Na', 'Kem', 'Tôm', 'Mèo Ú', 'Cà Rốt', 'Bơ'];
const BOT_AVATARS = ['cat', 'fish', 'chick', 'rabbit', 'turtle', 'bird'];

// ---------------------------------------------------------------------------------- tài khoản

const PROFILE_COLLECTION = 'profile';
const PROGRESS_COLLECTION = 'progress';
const DRAWINGS_COLLECTION = 'drawings';
const RESET_COLLECTION = 'password_reset';
const DOC_KEY = 'main';
const SYSTEM_USER_ID = '00000000-0000-0000-0000-000000000000';

const PASSWORD_MIN = 8, PASSWORD_MAX = 128;
const NAME_MIN = 3, NAME_MAX = 20;
const RESET_CODE_TTL_SEC = 15 * 60;       // mã quên mật khẩu hết hạn sau 15 phút
const RESET_MAX_ATTEMPTS = 5;             // nhập sai quá 5 lần → phải xin mã mới
const MAX_DRAWINGS = 100;                 // bộ sưu tập tối đa 100 bức
const MAX_DRAWING_POINTS = 6000;

// Giới hạn tần suất: tối đa `max` lần trong `win` giây (theo IP và/hoặc email)
const RATE_LIMITS: { [k: string]: { max: number; win: number } } = {
    login: { max: 20, win: 300 },
    loginEmail: { max: 8, win: 300 },
    register: { max: 5, win: 3600 },
    link: { max: 10, win: 3600 },
    resetRequest: { max: 3, win: 900 },
    resetConfirm: { max: 10, win: 900 },
    changePassword: { max: 5, win: 900 },
    profile: { max: 30, win: 300 },
};

// Bộ avatar có sẵn trong app (vẽ từ nét các màn "Con vật": AvatarIcons.cs)
const AVATARS = ['cat', 'fish', 'chick', 'rabbit', 'turtle', 'snail', 'butterfly', 'bird', 'crab', 'caterpillar'];
const GUEST_ANIMALS = ['Mèo', 'Thỏ', 'Cún', 'Vịt', 'Gấu', 'Cáo', 'Cú', 'Cá', 'Rùa', 'Sóc'];

const XP_WIN = 30, XP_DRAW = 15, XP_LOSS = 10;

// Mã lỗi gRPC (nkruntime.Codes) — client đổi sang câu tiếng Việt theo `key` trong message "KEY: mô tả"
const ERR = { INVALID: 3, NOT_FOUND: 5, EXISTS: 6, DENIED: 7, RATE: 8, PRECONDITION: 9, UNAUTH: 16 };

function env(ctx: nkruntime.Context, key: string, def: string): string {
    return (ctx.env && ctx.env[key]) || def;
}

function aiTimeout(ctx: nkruntime.Context): number {
    var v = parseInt(env(ctx, 'AI_TIMEOUT_MS', ''), 10);
    return v > 0 ? v : AI_TIMEOUT_MS;
}

function aiServiceUrl(ctx: nkruntime.Context): string {
    return (ctx.env && ctx.env['AI_SERVICE_URL']) || 'http://ai-service:8000';
}
