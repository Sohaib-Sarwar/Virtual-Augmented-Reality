using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Lab12.EditorTools
{
    public static class Lab12Tools
    {
        /// <summary>Adds (once) and selects a fixed Game view resolution, e.g. 1080x1920 "16:9 Portrait".</summary>
        public static string SetGameViewSize(int w, int h, string label)
        {
            var sizesType = Type.GetType("UnityEditor.GameViewSizes,UnityEditor");
            var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
            var instance = single.GetProperty("instance").GetValue(null);
            var group = sizesType.GetProperty("currentGroup").GetValue(instance);
            var groupType = group.GetType();
            int count = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
            int index = -1;
            for (int i = 0; i < count; i++)
            {
                var s = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                var st = s.GetType();
                if ((int)st.GetProperty("width").GetValue(s) == w && (int)st.GetProperty("height").GetValue(s) == h) { index = i; break; }
            }
            if (index < 0)
            {
                var gvsType = Type.GetType("UnityEditor.GameViewSize,UnityEditor");
                var gvstType = Type.GetType("UnityEditor.GameViewSizeType,UnityEditor");
                var ctor = gvsType.GetConstructor(new[] { gvstType, typeof(int), typeof(int), typeof(string) });
                var size = ctor.Invoke(new object[] { Enum.Parse(gvstType, "FixedResolution"), w, h, label });
                groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                index = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null) - 1;
            }
            var gvType = Type.GetType("UnityEditor.GameView,UnityEditor");
            var gv = EditorWindow.GetWindow(gvType, false, null, false);
            var m = gvType.GetMethod("SizeSelectionCallback", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            m.Invoke(gv, new object[] { index, null });
            gv.Repaint();
            return "game view size index " + index;
        }

        public static string PlayStatus()
        {
            if (!EditorApplication.isPlaying) return "not playing";
            var tim = UnityEngine.Object.FindFirstObjectByType<ARTrackedImageManager>();
            var fm = UnityEngine.Object.FindFirstObjectByType<ARFaceManager>();
            string s = "state=" + ARSession.state;
            if (tim != null) { s += " images=" + tim.trackables.count; foreach (var t in tim.trackables) s += " " + t.referenceImage.name + ":" + t.trackingState + "@" + t.transform.position.ToString("F2"); }
            if (fm != null) s += " faces=" + fm.trackables.count;
            var cam = Camera.main; if (cam) s += " cam=" + cam.transform.position.ToString("F2") + " " + cam.transform.eulerAngles.ToString("F0");
            return s;
        }
    }
}
