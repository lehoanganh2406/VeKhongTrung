using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VeCuChiTay.Account;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    public class PrivacyUI : AccountScreen
    {
        public const string PolicyText =
            "<b>Chính sách quyền riêng tư — Lớp Vẽ Của Bé</b>\n\n" +
            "<b>1. Dữ liệu chúng tôi lưu</b>\n• Tên hiển thị và hình đại diện bé chọn.\n• Email của bố mẹ (chỉ khi tạo tài khoản) để đăng nhập và lấy lại mật khẩu.\n" +
            "• Tiến độ chơi (số sao, sticker), bức vẽ trong Bộ sưu tập, kết quả trận Thách đấu, điểm hạng.\n" +
            "• Hình ảnh camera chỉ xử lý trên máy để nhận diện bàn tay, KHÔNG gửi đi đâu.\n\n" +
            "<b>2. Chúng tôi KHÔNG</b>\n• Không có trò chuyện (chat) tự do giữa người chơi.\n• Không hiển thị quảng cáo, không bán dữ liệu.\n" +
            "• Không thu thập vị trí, danh bạ, ảnh trong máy.\n\n" +
            "<b>3. Người chơi khác thấy gì</b>\nChỉ tên hiển thị, hình đại diện, bức vẽ trong trận và điểm hạng.\n\n" +
            "<b>4. Quyền của bố mẹ</b>\n• Xem, sửa tên/hình đại diện trong màn Hồ sơ.\n• Xóa tài khoản bất kỳ lúc nào: Hồ sơ > Xóa tài khoản. Mọi dữ liệu (hồ sơ, tiến độ, bức vẽ, lịch sử trận) bị xóa vĩnh viễn.\n\n" +
            "<b>5. Bảo mật</b>\nMật khẩu được mã hóa một chiều (bcrypt) trên máy chủ; ứng dụng không lưu mật khẩu. Kết nối máy chủ dùng HTTPS khi phát hành.\n\n" +
            "<b>6. Liên hệ</b>\nMọi câu hỏi về dữ liệu của bé, bố mẹ vui lòng liên hệ nhà phát triển qua email trong trang cửa hàng ứng dụng.";

        public void Build(Transform parent)
        {
            BuildFrame(parent, "Privacy", "Quyền riêng tư", true, new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.96f));
            var t = UIFactory.CreateText(_content, "PolicyText", PolicyText, 30, UITheme.TextColor, TextAnchor.UpperLeft);
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var fit = UIFactory.GetOrAdd<ContentSizeFitter>(t.gameObject);
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
