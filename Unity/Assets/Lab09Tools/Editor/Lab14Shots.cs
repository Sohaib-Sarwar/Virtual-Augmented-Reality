using System;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Lab14.EditorTools
{
    public static class Lab14Shots
    {
        public static GameObject Part(string side, string kind)
        {
            var c = Lab14Builder.Find(side + " Controller");
            if (kind == "ctrl") return c;
            if (kind == "poke") return c.GetComponentInChildren<XRPokeInteractor>(true).gameObject;
            return c.GetComponentInChildren<NearFarInteractor>(true).gameObject;
        }

        public static string Focus(GameObject go, string expand, float scroll = 0f)
        {
            Lab12.EditorTools.Lab12Shots.CloseFloating(); Lab12.EditorTools.Lab12Shots.Clean(); EditorUtility.FocusProjectWindow();
            Debug.unityLogger.filterLogType = LogType.Error;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            var keep = (expand ?? "").Split(',').Select(s => s.Trim()).ToList();
            foreach (var c in go.GetComponents<Component>())
                if (c != null) InternalEditorUtility.SetIsInspectorExpanded(c, keep.Contains("*") || keep.Contains(c.GetType().Name));
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            var sv = SceneView.lastActiveSceneView;
            if (sv != null) { sv.LookAt(go.transform.position, Quaternion.Euler(20f, go.transform.eulerAngles.y + 200f, 0f), 1.2f, false, true); sv.Repaint(); }
            InternalEditorUtility.RepaintAllViews();
            EditorApplication.delayCall += () => { Lab09.EditorTools.Lab09Shots.ScrollInspector(scroll); InternalEditorUtility.RepaintAllViews(); };
            return "focused " + go.name;
        }

        public static string FocusPart(string side, string kind, string expand, float scroll = 0f) => Focus(Part(side, kind), expand, scroll);
        public static string FocusName(string name, string expand, float scroll = 0f) => Focus(Lab14Builder.Find(name), expand, scroll);

        public static void Console()
        {
            var ed = typeof(Editor).Assembly;
            var console = ed.GetType("UnityEditor.ConsoleWindow");
            var project = ed.GetType("UnityEditor.ProjectBrowser");
            foreach (var old in Resources.FindObjectsOfTypeAll(console).Cast<EditorWindow>().Where(x => !x.docked).ToList()) old.Close();
            var gm = typeof(EditorWindow).GetMethods().First(x => x.Name == "GetWindow" && x.IsGenericMethodDefinition && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(Type[]));
            var w = (EditorWindow)gm.MakeGenericMethod(console).Invoke(null, new object[] { new[] { project } });
            w.Focus();
        }

        public static string Expand3D()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.AudioSourceInspector");
            var sb = new System.Text.StringBuilder();
            var inst = Resources.FindObjectsOfTypeAll(t);
            foreach (var f in t.GetFields(F))
            {
                sb.Append(f.Name + ":" + f.FieldType.Name + (f.IsStatic ? "(s) " : " "));
                if (!f.Name.Contains("3D") && !f.Name.Contains("Expanded")) continue;
                if (f.FieldType == typeof(bool))
                {
                    if (f.IsStatic) f.SetValue(null, true); else foreach (var o in inst) f.SetValue(o, true);
                }
                else if (f.FieldType.Name.Contains("Saved") || f.FieldType.Name.Contains("AnimBool"))
                {
                    var targets = f.IsStatic ? new object[] { null } : inst;
                    foreach (var o in targets)
                    {
                        var v = f.GetValue(o); if (v == null) continue;
                        var pv = v.GetType().GetProperty("value"); if (pv != null && pv.CanWrite) pv.SetValue(v, true);
                        var tv = v.GetType().GetProperty("target"); if (tv != null && tv.CanWrite) tv.SetValue(v, true);
                    }
                }
            }
            InternalEditorUtility.RepaintAllViews();
            return sb.ToString();
        }

        public static string ConsoleFilter(string text)
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var ed = typeof(EditorWindow).Assembly;
            var le = ed.GetType("UnityEditor.LogEntries");
            var m = le.GetMethod("SetFilteringText", F);
            m?.Invoke(null, new object[] { text == "warnings-off" ? "" : text });
            var cw = ed.GetType("UnityEditor.ConsoleWindow");
            foreach (var w in Resources.FindObjectsOfTypeAll(cw))
            {
                var f = cw.GetField("m_SearchText", F); f?.SetValue(w, text == "warnings-off" ? "" : text);
                ((EditorWindow)w).Repaint();
            }
            var flag = le.GetMethod("SetConsoleFlag", F);
            flag?.Invoke(null, new object[] { 256, text != "warnings-off" ? true : false });
            flag?.Invoke(null, new object[] { 128, true });
            return "filter " + (m != null) + " flag " + (flag != null);
        }

        public static void Project() { Lab12.EditorTools.Lab12Shots.CloseFloating(); EditorUtility.FocusProjectWindow(); }

        public static string Hold()
        {
            Lab09.EditorTools.Lab09Shots.RepaintAll();
            return Lab14Video.State();
        }
    }
}
