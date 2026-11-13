using System;
using UnityEngine;

namespace VeCuChiTay.Core
{
    /// <summary>Phiên bản + số build (ghi tự động khi build — Editor/AppIdentity.cs) để hiện ở Splash / Hồ sơ.</summary>
    [Serializable]
    public class BuildInfo
    {
        public string version;
        public int build;
        public string date;

        static BuildInfo _current;

        public static BuildInfo Current
        {
            get
            {
                if (_current != null) return _current;
                var ta = Resources.Load<TextAsset>("BuildInfo");
                try { _current = ta != null ? JsonUtility.FromJson<BuildInfo>(ta.text) : null; } catch (Exception) { }
                return _current ?? (_current = new BuildInfo { version = Application.version, build = 0, date = "" });
            }
        }

        public static string Label => Current.build > 0 ? $"Phiên bản {Application.version} (build {Current.build})" : $"Phiên bản {Application.version}";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _current = null;
    }
}
