using UnityEngine;
using VeCuChiTay.Core;

namespace VeCuChiTay.UI
{
    /// <summary>
    /// Gắn vào nút âm thanh (menu chính, HUD màn chơi): bấm = bật/tắt GameSettings.soundOn; biểu tượng tự đổi
    /// sound_on / sound_off mỗi khi cài đặt đổi (kể cả đổi ở nơi khác, ví dụ Cài đặt).
    /// </summary>
    [RequireComponent(typeof(DwellButton))]
    public class SoundToggle : MonoBehaviour
    {
        /// <summary>Thêm (hoặc dùng lại) SoundToggle trên nút và gắn hành động bấm.</summary>
        public static SoundToggle Attach(DwellButton b)
        {
            var t = UIFactory.GetOrAdd<SoundToggle>(b.gameObject);
            b.SetOnClick(Toggle);
            t.Refresh();
            return t;
        }

        public static void Toggle()
        {
            GameSettings.Current.soundOn = !GameSettings.Current.soundOn;
            GameSettings.Current.Save();
        }

        void OnEnable()
        {
            GameSettings.Changed -= Refresh;
            GameSettings.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => GameSettings.Changed -= Refresh;

        void Refresh()
        {
            var b = GetComponent<DwellButton>();
            if (b != null) UIFactory.SetIcon(b, GameSettings.Current.soundOn ? "sound_on" : "sound_off");
        }
    }
}
