using System.Collections.Generic;
using UnityEngine;

namespace VeCuChiTay.Inputs
{
    /// <summary>
    /// Gán các bàn tay của khung mới vào "khe" cố định (khe 0, khe 1) để mỗi tay giữ đúng nét đang vẽ của nó, dù nguồn
    /// trả tay theo thứ tự bất kỳ (MediaPipe Python đổi thứ tự giữa các khung):
    ///   1) cùng mã định danh với khe đang thấy tay ở khung trước (nguồn có bám theo, ví dụ BlazeHandTracker);
    ///   2) còn lại: ghép cặp (tay, khe đang thấy) GẦN NHẤT trước, chỉ khi dịch chuyển &lt; MaxJump (tránh nhảy sang tay kia);
    ///   3) tay chưa có khe → khe trống (chỉ số nhỏ trước), đánh dấu "mới" (Fresh) → không nối nét / không làm mượt từ chỗ cũ.
    /// Hàm thuần, không phụ thuộc Unity runtime → unit test.
    /// </summary>
    public static class HandSlotAssigner
    {
        public const int Slots = 2;
        /// <summary>Dịch chuyển tối đa giữa hai khung (đơn vị viewport) để vẫn coi là cùng một tay.</summary>
        public const float MaxJump = 0.3f;

        /// <param name="prevVisible">khe có tay ở khung trước</param>
        /// <param name="prevPos">vị trí viewport khung trước của từng khe</param>
        /// <param name="prevId">mã tay khung trước của từng khe (−1 = không có)</param>
        /// <param name="hands">các tay khung này (≤ Slots phần tử được xét)</param>
        /// <param name="slotOfHand">ra: khe của tay i (−1 = bỏ, khi có quá nhiều tay)</param>
        /// <param name="fresh">ra: khe vừa nhận một tay KHÔNG phải tay của nó ở khung trước</param>
        public static void Assign(bool[] prevVisible, Vector2[] prevPos, int[] prevId, IReadOnlyList<HandSample> hands,
            int[] slotOfHand, bool[] fresh)
        {
            int n = hands.Count;
            var taken = new bool[Slots];
            for (int s = 0; s < Slots; s++) fresh[s] = false;
            for (int i = 0; i < n; i++) slotOfHand[i] = -1;

            // 1) Theo mã định danh
            for (int i = 0; i < n; i++)
            {
                if (hands[i].Id < 0) continue;
                for (int s = 0; s < Slots; s++)
                {
                    if (taken[s] || !prevVisible[s] || prevId[s] != hands[i].Id) continue;
                    slotOfHand[i] = s;
                    taken[s] = true;
                    break;
                }
            }

            // 2) Ghép gần nhất (tham lam theo khoảng cách tăng dần)
            while (true)
            {
                int bestI = -1, bestS = -1;
                float best = MaxJump * MaxJump;
                for (int i = 0; i < n; i++)
                {
                    if (slotOfHand[i] >= 0) continue;
                    for (int s = 0; s < Slots; s++)
                    {
                        if (taken[s] || !prevVisible[s]) continue;
                        float d = (hands[i].ViewportPos - prevPos[s]).sqrMagnitude;
                        if (d < best) { best = d; bestI = i; bestS = s; }
                    }
                }
                if (bestI < 0) break;
                // Cùng chỗ nhưng đổi mã (tracker bắt lại tay / MediaPipe đổi nhãn trái-phải) → vẫn là tay đó, nối nét tiếp
                slotOfHand[bestI] = bestS;
                taken[bestS] = true;
            }

            // 3) Tay mới → khe trống, ưu tiên khe KHÔNG thấy tay ở khung trước (tay cũ có thể chỉ tạm khuất)
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (slotOfHand[i] >= 0) continue;
                    for (int s = 0; s < Slots; s++)
                    {
                        if (taken[s] || (pass == 0 && prevVisible[s])) continue;
                        slotOfHand[i] = s;
                        taken[s] = true;
                        fresh[s] = true;
                        break;
                    }
                }
            }
        }
    }
}
