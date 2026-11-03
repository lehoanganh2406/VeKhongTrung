using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VeCuChiTay.Recognition
{
    /// <summary>
    /// Lưu các mẫu người dùng tự "dạy" (JSON tại persistentDataPath/custom_templates.json).
    /// JsonUtility không hỗ trợ List lồng nhau nên dùng các lớp bọc: Template → Stroke → mảng float (x0,y0,x1,y1...).
    /// </summary>
    public static class CustomTemplateStore
    {
        [Serializable] public class StrokeData { public float[] xy; }
        [Serializable] public class TemplateData { public string label; public StrokeData[] strokes; }
        [Serializable] class FileData { public List<TemplateData> templates = new List<TemplateData>(); }

        static FileData _data;
        public static event Action Changed;

        static string FilePath => Path.Combine(Application.persistentDataPath, "custom_templates.json");

        static FileData Data
        {
            get
            {
                if (_data != null) return _data;
                _data = new FileData();
                try
                {
                    if (File.Exists(FilePath)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(FilePath)) ?? new FileData();
                }
                catch (Exception e) { Debug.LogWarning("[CustomTemplateStore] " + e.Message); }
                return _data;
            }
        }

        public static IEnumerable<(string label, List<List<Vector2>> strokes)> All()
        {
            foreach (var t in Data.templates)
            {
                if (t?.strokes == null) continue;
                yield return (t.label, ToStrokes(t));
            }
        }

        public static int Count(string label)
        {
            int n = 0;
            foreach (var t in Data.templates) if (t.label == label) n++;
            return n;
        }

        public static int TotalCount => Data.templates.Count;

        public static void Add(string label, IList<List<Vector2>> strokes)
        {
            var t = new TemplateData { label = label, strokes = new StrokeData[strokes.Count] };
            for (int i = 0; i < strokes.Count; i++)
            {
                var xy = new float[strokes[i].Count * 2];
                for (int k = 0; k < strokes[i].Count; k++) { xy[2 * k] = strokes[i][k].x; xy[2 * k + 1] = strokes[i][k].y; }
                t.strokes[i] = new StrokeData { xy = xy };
            }
            Data.templates.Add(t);
            Save();
        }

        /// <summary>Xóa mẫu đã dạy: của một nhãn, hoặc tất cả (label = null).</summary>
        public static void Remove(string label)
        {
            Data.templates.RemoveAll(t => label == null || t.label == label);
            Save();
        }

        static List<List<Vector2>> ToStrokes(TemplateData t)
        {
            var r = new List<List<Vector2>>();
            foreach (var s in t.strokes)
            {
                if (s?.xy == null) continue;
                var pts = new List<Vector2>(s.xy.Length / 2);
                for (int i = 0; i + 1 < s.xy.Length; i += 2) pts.Add(new Vector2(s.xy[i], s.xy[i + 1]));
                r.Add(pts);
            }
            return r;
        }

        static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data)); }
            catch (Exception e) { Debug.LogWarning("[CustomTemplateStore] Không lưu được: " + e.Message); }
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _data = null;
            Changed = null;
        }
    }
}
