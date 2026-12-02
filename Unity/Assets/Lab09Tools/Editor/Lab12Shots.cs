using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lab12.EditorTools
{
    public static class Lab12Shots
    {
        public static void Clean()
        {
            Lab09.EditorTools.Lab09Shots.CleanLogs();
            foreach (SceneView v in SceneView.sceneViews) v.drawGizmos = false;
            InternalEditorUtility.RepaintAllViews();
        }

        public static void CloseFloating()
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>().ToList())
            {
                var n = w.GetType().Name;
                if (n.Contains("UVCS") || n.Contains("ProjectSettings") || n.Contains("SettingsWindow") || n.Contains("PackageManager") || n.Contains("BuildProfile") || n.Contains("BuildPlayer"))
                    w.Close();
            }
        }

        static EditorWindow Place(string typePart, Rect r)
        {
            var w = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(x => x.GetType().Name.Contains(typePart));
            if (w != null) { w.position = r; w.Repaint(); }
            return w;
        }

        public static string XRManagement()
        {
            CloseFloating();
            SettingsService.OpenProjectSettings("Project/XR Plug-in Management");
            var w = Place("SettingsWindow", new Rect(330, 150, 1260, 820));
            return w != null ? "xr settings " + w.position : "no window";
        }

        public static string ProjectSettings(string path)
        {
            CloseFloating();
            SettingsService.OpenProjectSettings(path);
            var w = Place("SettingsWindow", new Rect(330, 120, 1260, 900));
            return w != null ? "settings " + w.position : "no window";
        }

        public static string Package(string name)
        {
            CloseFloating();
            UnityEditor.PackageManager.UI.Window.Open(name);
            var w = Place("PackageManager", new Rect(260, 130, 1400, 860));
            return w != null ? "pm " + w.position : "no window";
        }

        public static string BuildProfiles()
        {
            CloseFloating();
            EditorApplication.ExecuteMenuItem("File/Build Profiles");
            var w = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(x => x.GetType().Name.Contains("BuildProfile"));
            if (w != null) { w.position = new Rect(260, 120, 1400, 880); w.Repaint(); }
            return w != null ? "bp " + w.GetType().Name + " " + w.position : "no window";
        }

        public static string PlayerInspector(int section, float scroll)
        {
            CloseFloating();
            EditorPrefs.SetInt("PlayerSettings.ShownSection", section);
            Selection.activeObject = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Lab09.EditorTools.Lab09Shots.ScrollInspector(scroll);
            InternalEditorUtility.RepaintAllViews();
            return Lab09.EditorTools.Lab09Shots.InspectorInfo();
        }

        public static GameObject Find(string name)
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null)
                return stage.prefabContentsRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)?.gameObject;
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                foreach (var root in EditorSceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                    if (t != null) return t.gameObject;
                }
            return null;
        }

        /// <summary>Select an object, fold every component except the listed ones and frame a target in the Scene view.</summary>
        public static string Focus(string objectName, string expand, string frameOn, float yaw, float pitch, float size)
        {
            var go = Find(objectName);
            if (go == null) return "missing " + objectName;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            var keep = (expand ?? "").Split(',').Select(s => s.Trim()).ToList();
            foreach (var c in go.GetComponents<Component>())
                if (c != null) InternalEditorUtility.SetIsInspectorExpanded(c, keep.Contains("*") || keep.Contains(c.GetType().Name));
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            var sv = SceneView.lastActiveSceneView;
            var target = string.IsNullOrEmpty(frameOn) ? go : Find(frameOn) ?? go;
            if (sv != null)
            {
                var rs = target.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
                var centre = target.transform.position;
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); centre = b.center; }
                sv.LookAt(centre, Quaternion.Euler(pitch, yaw, 0f), size, false, true);
                sv.Repaint();
            }
            InternalEditorUtility.RepaintAllViews();
            return "focused " + objectName;
        }

        public static string ScrollWindow(string typePart, float y)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>().Where(x => x.GetType().Name.Contains(typePart)))
            {
                foreach (var sv in w.rootVisualElement.Query<ScrollView>().ToList())
                {
                    float max = Mathf.Max(0f, sv.contentContainer.layout.height - sv.contentViewport.layout.height);
                    sv.scrollOffset = new Vector2(0, y < 0 ? max : Mathf.Min(y, max));
                    sb.Append($"{w.GetType().Name} sv={sv.name} content={sv.contentContainer.layout.height} view={sv.contentViewport.layout.height}; ");
                }
                // IMGUI settings providers keep their own scroll position
                System.Reflection.FieldInfo f = null;
                for (var t = w.GetType(); t != null && f == null; t = t.BaseType)
                    f = t.GetField("m_PosRight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(w, new Vector2(0, y)); sb.Append("m_PosRight set; "); }
                foreach (var c in w.rootVisualElement.Query<IMGUIContainer>().ToList()) c.MarkDirtyRepaint();
                w.Repaint();
            }
            return sb.ToString();
        }

        public static string DumpWindow(string typePart)
        {
            var sb = new System.Text.StringBuilder();
            var w = Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(x => x.GetType().Name.Contains(typePart));
            if (w == null) return "none";
            for (var t = w.GetType(); t != null && t != typeof(EditorWindow); t = t.BaseType)
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
                    sb.Append(t.Name + "." + f.Name + ":" + f.FieldType.Name + "; ");
            sb.Append("\nVE: " + string.Join(",", w.rootVisualElement.Query<VisualElement>().ToList().Select(v => v.GetType().Name + "#" + v.name).Take(60)));
            return sb.ToString();
        }

        public static string OpenPrefab(string path)
        {
            var stage = PrefabStageUtility.OpenPrefab(path);
            return stage != null ? "prefab " + stage.prefabContentsRoot.name : "failed";
        }

        public static void ClosePrefab()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null) return;
            if (stage.scene.isDirty) PrefabUtility.SaveAsPrefabAsset(stage.prefabContentsRoot, stage.assetPath);
            StageUtility.GoToMainStage();
        }

        public static void SetActive(string name, bool on)
        {
            var go = Find(name); if (go != null) go.SetActive(on);
        }

        public static void ExpandHierarchy(string name)
        {
            var go = Find(name); if (go == null) return;
            var hw = typeof(Editor).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
            var w = Resources.FindObjectsOfTypeAll(hw).FirstOrDefault() as EditorWindow;
            var m = hw.GetMethod("SetExpandedRecursive", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            m?.Invoke(w, new object[] { go.GetInstanceID(), true });
        }

        public static void CollapseHierarchy(string name)
        {
            var go = Find(name); if (go == null) return;
            var hw = typeof(Editor).Assembly.GetType("UnityEditor.SceneHierarchyWindow");
            var w = Resources.FindObjectsOfTypeAll(hw).FirstOrDefault() as EditorWindow;
            var m = hw.GetMethod("SetExpandedRecursive", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            m?.Invoke(w, new object[] { go.GetInstanceID(), false });
        }
    }
}
