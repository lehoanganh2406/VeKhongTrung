// Điểm hạng (leaderboard "rank_points") và lịch sử trận (storage).

function readRank(nk: nkruntime.Nakama, userId: string): number {
    var list = nk.leaderboardRecordsList(RANK_LEADERBOARD, [userId], 1);
    var recs = list && list.ownerRecords;
    return recs && recs.length > 0 ? Number(recs[0].score) : 0;
}

// Cộng/trừ điểm hạng (không âm). Dùng toán tử SET để ghi giá trị tuyệt đối.
function applyRank(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, username: string,
                   delta: number): { before: number; after: number } {
    var before = 0, after = 0;
    try {
        before = readRank(nk, userId);
        after = Math.max(0, before + delta);
        nk.leaderboardRecordWrite(RANK_LEADERBOARD, userId, username, after, 0, {}, nkruntime.OverrideOperator.SET);
    } catch (e) {
        logger.error('Lỗi cập nhật điểm hạng %s: %s', userId, '' + e);
    }
    return { before: before, after: after };
}

function saveHistory(nk: nkruntime.Nakama, logger: nkruntime.Logger, userId: string, matchId: string, entry: any): void {
    try {
        nk.storageWrite([{
            collection: HISTORY_COLLECTION, key: matchId, userId: userId, value: entry,
            permissionRead: 1, permissionWrite: 0,
        }]);
    } catch (e) {
        logger.error('Lỗi lưu lịch sử trận: %s', '' + e);
    }
}
