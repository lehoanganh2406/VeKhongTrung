using NUnit.Framework;
using UnityEngine;
using VeCuChiTay.Account;

namespace VeCuChiTay.Tests
{
    /// <summary>Ảnh đại diện tải lên: cắt vuông giữa ảnh + khoét tròn (AvatarPhoto.CircleCrop, hàm thuần).</summary>
    public class AvatarPhotoTests
    {
        [Test]
        public void CircleCrop_CentersSquare_AndMakesCornersTransparent()
        {
            // Ảnh ngang 30×10: trái đỏ (x<10), giữa xanh lá (10..19), phải xanh dương → cắt vuông phải lấy phần giữa
            int w = 30, h = 10;
            var src = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    src[y * w + x] = x < 10 ? new Color32(255, 0, 0, 255) : x < 20 ? new Color32(0, 255, 0, 255) : new Color32(0, 0, 255, 255);
            const int size = 64;
            var dst = AvatarPhoto.CircleCrop(src, w, h, size);
            Assert.AreEqual(size * size, dst.Length);
            var center = dst[(size / 2) * size + size / 2];
            Assert.AreEqual(255, center.a);
            Assert.Greater(center.g, 200, "tâm ảnh phải là phần GIỮA (xanh lá)");
            Assert.Less(center.r, 40);
            Assert.AreEqual(0, dst[0].a, "góc ngoài vòng tròn phải trong suốt");
            Assert.AreEqual(0, dst[size * size - 1].a);
            var edge = dst[(size / 2) * size + 0];   // mép trái giữa: nằm trên vòng → alpha một phần / đầy
            Assert.Greater(edge.a, 0);
        }

        [Test]
        public void CircleCrop_PortraitImage_UsesMiddle()
        {
            int w = 4, h = 12;
            var src = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    src[y * w + x] = y >= 4 && y < 8 ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
            var dst = AvatarPhoto.CircleCrop(src, w, h, 16);
            Assert.Less(dst[8 * 16 + 8].r, 30, "ảnh dọc → lấy dải giữa (đen)");
        }
    }
}
