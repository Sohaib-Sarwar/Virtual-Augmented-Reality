using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lab 03 – one-click scene builder.
/// Menu:  Tools > Lab 03 > Build Lab Task Scene (Arena)
///        Tools > Lab 03 > Build Mini Tasks Scene
///        Tools > Lab 03 > Export Unity Package...
///
/// Generates (inside Assets/Lab03):
///   Textures/          procedural PNG textures (checker, brick + normal map, wood, hazard, brushed metal)
///   Materials/         Lit, Specular (Simple Lit / Legacy Specular), Unlit, Transparent, Emissive materials
///   PhysicsMaterials/  Bouncy, Ice, Rubber, Wood, Metal
///   Prefabs/           6 physics prefabs + 1 Prefab Variant
///   Scenes/            Lab03_Arena.unity, Lab03_MiniTasks.unity
/// Works with URP (Unity 6 "Universal 3D" template) and the Built-in Render Pipeline.
/// </summary>
public static class Lab03SceneBuilder
{
    const string Root = "Assets/Lab03";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string PhysDir = Root + "/PhysicsMaterials";
    const string PrefabDir = Root + "/Prefabs";
    const string SceneDir = Root + "/Scenes";
    const string ArenaScenePath = SceneDir + "/Lab03_Arena.unity";
    const string MiniScenePath = SceneDir + "/Lab03_MiniTasks.unity";

    enum Pipeline { BuiltIn, URP, HDRP }

    class LabAssets
    {
        public Texture2D texChecker, texBrick, texBrickNormal, texWood, texHazard, texBrushed;
        public Material floor, brick, rampWood, hazard, iceFloor, plasticRed, plasticBlue, chrome, crate,
                        glass, emissive, specularGold, unlitMarker, showcase, rubber;
        public PhysicsMaterial bouncy, ice, rubberPM, wood, metal;
        public GameObject pBall, pBallBlueVariant, pIceCube, pCapsule, pCrate, pOrb;
        public GameObject[] AllPrefabs => new[] { pBall, pBallBlueVariant, pIceCube, pCapsule, pCrate, pOrb };
    }

    // =====================================================================
    // MENU ITEMS
    // =====================================================================
    [MenuItem("Tools/Lab 03/Build Lab Task Scene (Arena)", priority = 1)]
    public static void BuildArenaScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            LabAssets a = BuildAssets();
            EditorUtility.DisplayProgressBar("Lab 03", "Building arena scene...", 0.9f);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            GameObject showcase = BuildArena(a, scene);
            EnsureFolder(SceneDir);
            EditorSceneManager.SaveScene(scene, ArenaScenePath);
            AddScenesToBuildSettings(ArenaScenePath);
            Selection.activeGameObject = showcase;
            Debug.Log($"[Lab03] Arena scene built and saved to {ArenaScenePath}. Press Play!");
        }
        finally { EditorUtility.ClearProgressBar(); }

        EditorUtility.DisplayDialog("Lab 03",
            "Arena scene built and saved.\n\nPress Play to run it. Open the Console (Window > General > Console) " +
            "to see the Awake/Start/Update/LateUpdate messages.\n\nTip: set Active Input Handling to 'Both' " +
            "(Project Settings > Player) so the classic Input class and OnMouseDown work.", "OK");
    }

    [MenuItem("Tools/Lab 03/Build Mini Tasks Scene", priority = 2)]
    public static void BuildMiniTasksScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            LabAssets a = BuildAssets();
            EditorUtility.DisplayProgressBar("Lab 03", "Building mini tasks scene...", 0.9f);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            BuildMiniTasks(a, scene);
            EnsureFolder(SceneDir);
            EditorSceneManager.SaveScene(scene, MiniScenePath);
            AddScenesToBuildSettings(MiniScenePath);
            Debug.Log($"[Lab03] Mini tasks scene built and saved to {MiniScenePath}. Press Play and watch the Console.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    [MenuItem("Tools/Lab 03/Export Unity Package...", priority = 20)]
    public static void ExportLabPackage()
    {
        string path = EditorUtility.SaveFilePanel("Export Lab 03 Unity package", "",
            "Lab03_YourName_RegNo.unitypackage", "unitypackage");
        if (string.IsNullOrEmpty(path)) return;
        AssetDatabase.ExportPackage(Root, path, ExportPackageOptions.Recurse);
        Debug.Log($"[Lab03] Exported {Root} to {path}");
        EditorUtility.RevealInFinder(path);
    }

    // =====================================================================
    // ASSETS
    // =====================================================================
    static LabAssets BuildAssets()
    {
        var a = new LabAssets();
        foreach (string d in new[] { TexDir, MatDir, PhysDir, PrefabDir, SceneDir }) EnsureFolder(d);

        // ---------- Textures (Section 3a) ----------
        EditorUtility.DisplayProgressBar("Lab 03", "Generating textures...", 0.1f);
        a.texChecker = MakeTexture("T_Checker", 256, CheckerPixel);
        a.texBrick = MakeTexture("T_Brick", 256, BrickPixel);
        a.texBrickNormal = MakeTexture("T_Brick_Normal", 256, BrickNormalPixel, true);
        a.texWood = MakeTexture("T_Wood", 256, WoodPixel);
        a.texHazard = MakeTexture("T_Hazard", 128, HazardPixel);
        a.texBrushed = MakeTexture("T_BrushedMetal", 256, BrushedPixel);

        // ---------- Materials + shaders (Sections 3 & 4) ----------
        EditorUtility.DisplayProgressBar("Lab 03", "Creating materials...", 0.35f);
        a.floor = MakeLit("M_Floor_Checker", Color.white, a.texChecker, new Vector2(15, 15), 0f, 0.25f);
        a.brick = MakeLit("M_Wall_Brick", Color.white, a.texBrick, new Vector2(8, 1), 0f, 0.1f, a.texBrickNormal);
        a.rampWood = MakeLit("M_Ramp_Wood", new Color(1f, 0.95f, 0.9f), a.texWood, new Vector2(3, 1), 0f, 0.35f);
        a.hazard = MakeLit("M_Hazard_Stripes", Color.white, a.texHazard, new Vector2(4, 4), 0f, 0.4f);
        a.iceFloor = MakeLit("M_Ice_Rink", new Color(0.75f, 0.92f, 1f), null, Vector2.one, 0.1f, 0.97f);
        a.plasticRed = MakeLit("M_Plastic_Red", new Color(0.9f, 0.12f, 0.1f), null, Vector2.one, 0f, 0.85f);
        a.plasticBlue = MakeLit("M_Plastic_Blue", new Color(0.1f, 0.35f, 0.95f), null, Vector2.one, 0f, 0.85f);
        a.chrome = MakeLit("M_Metal_Chrome", new Color(0.85f, 0.85f, 0.9f), a.texBrushed, Vector2.one, 1f, 0.8f);
        a.crate = MakeLit("M_Crate_Wood", new Color(1f, 0.85f, 0.65f), a.texWood, Vector2.one, 0f, 0.2f);
        a.rubber = MakeLit("M_Rubber_Matte", new Color(0.12f, 0.12f, 0.13f), null, Vector2.one, 0f, 0.05f);
        a.glass = MakeTransparent("M_Glass_Transparent", new Color(0.6f, 0.9f, 1f, 0.35f));
        a.emissive = MakeEmissive("M_Emissive_Glow", new Color(0.2f, 1f, 0.5f), new Color(0.2f, 1f, 0.5f) * 3f);
        a.showcase = MakeEmissive("M_Showcase_Scripted", new Color(1f, 0.4f, 0.1f), new Color(1f, 0.4f, 0.1f));
        a.specularGold = MakeSpecular("M_Specular_Gold", new Color(0.85f, 0.65f, 0.2f), new Color(1f, 0.95f, 0.8f));
        a.unlitMarker = MakeUnlit("M_Unlit_Marker", new Color(1f, 0.85f, 0.1f));

        // ---------- Physics Materials (Section 2) ----------
        EditorUtility.DisplayProgressBar("Lab 03", "Creating physics materials...", 0.55f);
        a.bouncy = MakePhysicsMaterial("PM_Bouncy", 0.2f, 0.2f, 0.9f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Maximum);
        a.ice = MakePhysicsMaterial("PM_Ice", 0.02f, 0.02f, 0.05f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Average);
        a.rubberPM = MakePhysicsMaterial("PM_Rubber", 0.9f, 1.0f, 0.3f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Average);
        a.wood = MakePhysicsMaterial("PM_Wood", 0.5f, 0.6f, 0.15f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);
        a.metal = MakePhysicsMaterial("PM_Metal", 0.25f, 0.3f, 0.05f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);

        // ---------- Prefabs + Variant (Section 12) ----------
        EditorUtility.DisplayProgressBar("Lab 03", "Creating prefabs...", 0.7f);
        a.pBall = MakePhysicsPrefab("P_BouncyBall", PrimitiveType.Sphere, Vector3.one * 0.7f, a.plasticRed, a.bouncy, 0.4f, 0.05f, 0.05f);
        a.pIceCube = MakePhysicsPrefab("P_IceCube", PrimitiveType.Cube, Vector3.one * 0.7f, a.glass, a.ice, 0.8f, 0f, 0.05f);
        a.pCapsule = MakePhysicsPrefab("P_HeavyCapsule", PrimitiveType.Capsule, Vector3.one * 0.6f, a.chrome, a.rubberPM, 5f, 0.1f, 0.5f);
        a.pCrate = MakePhysicsPrefab("P_WoodCrate", PrimitiveType.Cube, Vector3.one * 0.8f, a.crate, a.wood, 1.5f, 0.05f, 0.1f);
        a.pOrb = MakeGlowOrbPrefab(a);
        a.pBallBlueVariant = MakeVariant(a.pBall, "P_BouncyBall_Blue_Variant", a.plasticBlue, Vector3.one * 0.5f);

        AssetDatabase.SaveAssets();
        return a;
    }

    // =====================================================================
    // LAB TASK SCENE
    // =====================================================================
    static GameObject BuildArena(LabAssets a, UnityEngine.SceneManagement.Scene scene)
    {
        Camera cam = null;
        Light sun = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (cam == null) cam = go.GetComponent<Camera>();
            if (sun == null) sun = go.GetComponent<Light>();
        }

        Transform env = new GameObject("--- ENVIRONMENT ---").transform;
        Transform lights = new GameObject("--- LIGHTING ---").transform;
        Transform prefabRoot = new GameObject("--- PREFAB INSTANCES ---").transform;
        Transform labels = new GameObject("--- LABELS ---").transform;

        // ---------- Room / arena ----------
        Box("Floor", env, new Vector3(0, -0.5f, 0), new Vector3(30, 1, 30), a.floor, a.wood);
        Box("Wall_North", env, new Vector3(0, 1.5f, 15.25f), new Vector3(31, 3, 0.5f), a.brick, a.wood);
        Box("Wall_South", env, new Vector3(0, 1.5f, -15.25f), new Vector3(31, 3, 0.5f), a.brick, a.wood);
        Box("Wall_East", env, new Vector3(15.25f, 1.5f, 0), new Vector3(0.5f, 3, 31), a.brick, a.wood);
        Box("Wall_West", env, new Vector3(-15.25f, 1.5f, 0), new Vector3(0.5f, 3, 31), a.brick, a.wood);
        Box("Ice_Rink", env, new Vector3(1.0f, -0.01f, -6f), new Vector3(8, 0.04f, 7), a.iceFloor, a.ice);

        // ---------- Ramps & platforms (sliding / rolling path) ----------
        Ramp("Ramp_A_SpawnChute", env, new Vector3(-6f, 6.5f, 8f), 0f, 18f, 10f, 3f, a.rampWood, a.chrome, a.wood, a.metal, true);
        Ramp("Ramp_C_Main", env, new Vector3(0.5f, 2.05f, 4.2f), 90f, 15f, 12f, 4f, a.rampWood, a.chrome, a.wood, a.metal, true);
        Box("Glass_CatchPanel", env, new Vector3(3.0f, 3.5f, 8.2f), new Vector3(0.3f, 7f, 5f), a.glass, a.metal);
        Pillar(env, new Vector3(-10f, 0, 8f), 7.55f, a.chrome);
        Pillar(env, new Vector3(-3f, 0, 8f), 5.28f, a.chrome);
        Pillar(env, new Vector3(0.5f, 0, 9.3f), 3.18f, a.chrome);
        Pillar(env, new Vector3(0.5f, 0, 3f), 1.49f, a.chrome);

        Transform frictionRamp = Ramp("Ramp_D_FrictionTest", env, new Vector3(8f, 1.6f, 6f), 90f, 20f, 7f, 3f, a.rampWood, a.chrome, a.wood, a.metal, true);
        Box("BouncePad", env, new Vector3(8f, 0.1f, -6f), new Vector3(4f, 0.2f, 4f), a.emissive, a.bouncy);
        Box("Platform_PrefabDisplay", env, new Vector3(12.8f, 0.5f, -1f), new Vector3(3f, 1f, 11f), a.specularGold, a.rubberPM);

        // ---------- Spawner (released prefabs) ----------
        Transform spawnPoint = new GameObject("SpawnPoint").transform;
        spawnPoint.position = new Vector3(-10f, 10f, 8f);
        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        marker.name = "SpawnMarker (Unlit, no collider)";
        Object.DestroyImmediate(marker.GetComponent<Collider>());
        marker.transform.SetParent(spawnPoint, false);
        marker.transform.localPosition = new Vector3(0, 0.9f, 0);
        marker.transform.localScale = Vector3.one * 0.35f;
        marker.GetComponent<Renderer>().sharedMaterial = a.unlitMarker;

        var spawnerGO = new GameObject("PrefabSpawner");
        var spawner = spawnerGO.AddComponent<PrefabSpawner>();
        spawner.prefabs = a.AllPrefabs;
        spawner.spawnPoint = spawnPoint;
        spawner.launchDirection = Vector3.right;
        spawner.launchSpeed = 1.5f;
        spawnPoint.SetParent(spawnerGO.transform, true);

        // ---------- Prefab instances placed in the scene ----------
        // Crate stack (gets knocked over by the scripted object)
        int[] rows = { 4, 3, 2, 1 };
        for (int r = 0; r < rows.Length; r++)
            for (int i = 0; i < rows[r]; i++)
            {
                float x = -5f + (i - (rows[r] - 1) * 0.5f) * 0.82f;
                PlacePrefab(a.pCrate, prefabRoot, new Vector3(x, 0.41f + r * 0.81f, -5f), Quaternion.identity, $"Crate_Stack_{r}_{i}");
            }

        // Balls dropped onto the bounce pad at scene start
        PlacePrefab(a.pBall, prefabRoot, new Vector3(7.5f, 5f, -6.5f), Quaternion.identity, "BouncePad_Ball_1");
        PlacePrefab(a.pBallBlueVariant, prefabRoot, new Vector3(8f, 7f, -6f), Quaternion.identity, "BouncePad_BlueVariant_2");
        PlacePrefab(a.pBall, prefabRoot, new Vector3(8.5f, 9f, -5.5f), Quaternion.identity, "BouncePad_Ball_3");

        // Friction test: same slope, different physics materials
        Quaternion rampRot = frictionRamp.rotation;
        PlacePrefab(a.pIceCube, prefabRoot, frictionRamp.TransformPoint(new Vector3(-1.5f, 0.57f, -0.7f)), rampRot, "FrictionTest_IceCube (slides)");
        PlacePrefab(a.pCrate, prefabRoot, frictionRamp.TransformPoint(new Vector3(-1.5f, 0.62f, 0.7f)), rampRot, "FrictionTest_WoodCrate (sticks)");
        PlacePrefab(a.pBall, prefabRoot, frictionRamp.TransformPoint(new Vector3(-2.6f, 0.57f, 0f)), rampRot, "FrictionTest_Ball (rolls)");

        // Display row – one instance of every prefab (edit a prefab asset and these update)
        float[] zs = { -5f, -3.4f, -1.8f, -0.2f, 1.4f, 3f };
        GameObject[] all = a.AllPrefabs;
        for (int i = 0; i < all.Length; i++)
        {
            bool capsule = all[i] == a.pCapsule;
            float y = 1.02f + (capsule ? 0.3f : 0.4f);
            Quaternion rot = capsule ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            PlacePrefab(all[i], prefabRoot, new Vector3(12.8f, y, zs[i]), rot, "Display_" + all[i].name);
        }

        // ---------- Scripted object ----------
        GameObject showcase = GameObject.CreatePrimitive(PrimitiveType.Cube);
        showcase.name = "Scripted_Showcase (custom C# script)";
        showcase.transform.position = new Vector3(4f, 1.1f, -5f);
        showcase.transform.localScale = Vector3.one * 1.2f;
        showcase.GetComponent<Renderer>().sharedMaterial = a.showcase;
        var srb = showcase.AddComponent<Rigidbody>();
        srb.isKinematic = true;
        srb.useGravity = false;
        srb.interpolation = RigidbodyInterpolation.Interpolate;
        srb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var sc = showcase.AddComponent<ScriptedShowcase>();
        sc.colliderMaterials = new[] { a.bouncy, a.ice, a.rubberPM };

        // ---------- Lighting (Section 5) ----------
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.26f);

        if (sun == null) sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.name = "Sun (Directional)";
        sun.type = LightType.Directional;
        sun.transform.SetParent(lights, true);
        sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.intensity = 0.6f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.75f;

        MakeLight("Point_Warm_SpawnZone", lights, LightType.Point, new Vector3(-6f, 9.5f, 5.5f), new Color(1f, 0.55f, 0.2f), 4f, 12f, LightShadows.Soft, 0.6f);
        MakeLight("Point_Green_BouncePad", lights, LightType.Point, new Vector3(8f, 3f, -6f), new Color(0.3f, 1f, 0.4f), 3f, 8f, LightShadows.Hard, 0.4f);
        MakeLight("Point_Purple_Display", lights, LightType.Point, new Vector3(11f, 3.5f, -1f), new Color(0.7f, 0.3f, 1f), 3f, 10f, LightShadows.None, 0f);
        MakeLight("Spot_Cyan_IceRink", lights, LightType.Spot, new Vector3(0.5f, 9f, -6f), new Color(0.4f, 0.85f, 1f), 10f, 15f, LightShadows.Soft, 1f, new Vector3(0.5f, 0f, -6f), 60f, 40f);
        MakeLight("Spot_Magenta_CrateStack", lights, LightType.Spot, new Vector3(-12f, 6f, -12f), new Color(1f, 0.25f, 0.8f), 12f, 18f, LightShadows.Hard, 0.9f, new Vector3(-5f, 0.5f, -5f), 35f, 25f);
        MakeLight("Spot_White_Spawner", lights, LightType.Spot, new Vector3(-8f, 13f, 3f), Color.white, 8f, 16f, LightShadows.Soft, 0.8f, new Vector3(-8f, 7f, 8f), 30f, 20f);

        // ---------- Labels ----------
        Label(labels, "SPAWNER", new Vector3(-10f, 11.8f, 8f), new Color(1f, 0.85f, 0.2f));
        Label(labels, "RAMP CHUTE", new Vector3(-5f, 9f, 8f), Color.white);
        Label(labels, "FRICTION TEST\nice slides · wood sticks · ball rolls", new Vector3(8f, 4.5f, 6f), Color.white);
        Label(labels, "BOUNCE PAD", new Vector3(8f, 2.4f, -6f), new Color(0.5f, 1f, 0.6f));
        Label(labels, "SCRIPTED OBJECT + ICE RINK", new Vector3(0.5f, 4.2f, -6f), new Color(0.5f, 0.9f, 1f));
        Label(labels, "PREFAB INSTANCES\nedit a prefab -> every copy updates", new Vector3(12.8f, 3.2f, -1f), new Color(0.85f, 0.7f, 1f));
        Label(labels, "CRATE STACK", new Vector3(-5f, 4.4f, -5f), new Color(1f, 0.6f, 0.9f));

        // ---------- Camera + HUD ----------
        if (cam == null) cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(16f, 15f, -22f);
        cam.transform.LookAt(new Vector3(0f, 2f, 0f));
        cam.farClipPlane = 200f;
        var orbit = cam.gameObject.AddComponent<CameraOrbit>();
        orbit.target = new Vector3(0f, 2f, 0f);

        var hud = new GameObject("HUD (OnGUI)").AddComponent<Lab03HUD>();
        hud.spawner = spawner;
        hud.showcase = sc;

        return showcase;
    }

    // =====================================================================
    // MINI TASKS SCENE
    // =====================================================================
    static void BuildMiniTasks(LabAssets a, UnityEngine.SceneManagement.Scene scene)
    {
        Camera cam = null;
        foreach (GameObject go in scene.GetRootGameObjects())
            if (cam == null) cam = go.GetComponent<Camera>();

        Transform labels = new GameObject("--- LABELS ---").transform;
        Box("Ground", null, new Vector3(0, -0.5f, 0), new Vector3(24, 1, 16), a.floor, a.wood);

        // Section 7 – Awake vs Start (two objects)
        var s7a = Prim("S7_AwakeStart_Object_A", PrimitiveType.Cube, new Vector3(-7f, 0.5f, 4f), a.plasticRed);
        s7a.AddComponent<AwakeStartDemo>();
        var s7b = Prim("S7_AwakeStart_Object_B", PrimitiveType.Cube, new Vector3(-5.5f, 0.5f, 4f), a.plasticBlue);
        s7b.AddComponent<AwakeStartDemo>();
        Label(labels, "S7: Awake / Start", new Vector3(-6.25f, 2f, 4f), Color.white);

        // Section 8 – Hello, Unity!
        var s8 = Prim("S8_MessagePrinter", PrimitiveType.Cube, new Vector3(-2f, 0.5f, 4f), a.crate);
        s8.AddComponent<MessagePrinter>();
        Label(labels, "S8: MessagePrinter", new Vector3(-2f, 2f, 4f), Color.white);

        // Section 9 – ChangeObjectBehavior
        var s9 = Prim("S9_ChangeObjectBehavior", PrimitiveType.Cube, new Vector3(-4f, 0.5f, 0f), a.showcase);
        s9.AddComponent<ChangeObjectBehavior>();
        Label(labels, "S9: ChangeObjectBehavior\narrows move · Q/E rotate · Z/X scale", new Vector3(-4f, 2.2f, 0f), Color.white);

        // Section 10 – Update vs FixedUpdate
        var s10u = Prim("S10_MovedIn_Update", PrimitiveType.Cube, new Vector3(4f, 0.5f, 1f), a.plasticRed);
        Object.DestroyImmediate(s10u.GetComponent<Collider>());
        var s10f = Prim("S10_MovedIn_FixedUpdate", PrimitiveType.Cube, new Vector3(4f, 0.5f, -0.5f), a.plasticBlue);
        Object.DestroyImmediate(s10f.GetComponent<Collider>());
        var s10rb = s10f.AddComponent<Rigidbody>();
        s10rb.isKinematic = true;
        s10rb.interpolation = RigidbodyInterpolation.None;
        var s10 = new GameObject("S10_UpdateVsFixedUpdate").AddComponent<UpdateVsFixedUpdate>();
        s10.movedInUpdate = s10u.transform;
        s10.movedInFixedUpdate = s10rb;
        Label(labels, "S10: red = Update · blue = FixedUpdate", new Vector3(4f, 2f, 0.25f), Color.white);

        // Section 11 – runtime physics
        var s11 = Prim("S11_MyPhysicsScript_Ball", PrimitiveType.Sphere, new Vector3(-6f, 3f, -4f), a.chrome);
        s11.GetComponent<Collider>().sharedMaterial = a.rubberPM;
        var s11rb = s11.AddComponent<Rigidbody>();
        s11rb.mass = 1f;
        s11rb.interpolation = RigidbodyInterpolation.Interpolate;
        s11.AddComponent<MyPhysicsScript>();
        Label(labels, "S11: MyPhysicsScript (AddForce)", new Vector3(-6f, 2.5f, -4f), Color.white);

        // Section 12 – PrefabManager in an empty container
        var s12 = new GameObject("S12_PrefabContainer (PrefabManager)");
        s12.transform.position = new Vector3(0f, 0f, -4f);
        var pm = s12.AddComponent<PrefabManager>();
        pm.prefabToInstantiate = a.pBall;
        pm.spawnPosition = new Vector3(-1f, 4f, -4f);
        pm.count = 5;
        Label(labels, "S12: PrefabManager (Instantiate)", new Vector3(0.5f, 2.5f, -4f), Color.white);

        // Section 13 – Input class
        var s13 = Prim("S13_InputDemo_Jumper", PrimitiveType.Cube, new Vector3(6f, 0.5f, -4f), a.emissive);
        var s13rb = s13.AddComponent<Rigidbody>();
        s13rb.interpolation = RigidbodyInterpolation.Interpolate;
        s13.AddComponent<InputDemo>();
        Label(labels, "S13: InputDemo\nSpace jump · click recolour · W hold", new Vector3(6f, 2.2f, -4f), Color.white);

        if (cam == null) cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.transform.position = new Vector3(0f, 9f, -15f);
        cam.transform.LookAt(new Vector3(0f, 0.5f, 0f));
    }

    // =====================================================================
    // SCENE HELPERS
    // =====================================================================
    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, PhysicsMaterial pm,
                          bool local = false, Quaternion? rot = null)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        if (local)
        {
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
        }
        else
        {
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
        }
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (pm != null) go.GetComponent<Collider>().sharedMaterial = pm;
        go.isStatic = true;
        return go;
    }

    static GameObject Prim(string name, PrimitiveType type, Vector3 pos, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = pos;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    /// <summary>Ramp whose length runs along its local X axis and slopes DOWN towards local +X.</summary>
    static Transform Ramp(string name, Transform parent, Vector3 center, float yaw, float slope, float length, float width,
                          Material surface, Material railMat, PhysicsMaterial surfacePM, PhysicsMaterial railPM, bool rails)
    {
        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.position = center;
        root.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, -slope);
        root.gameObject.isStatic = true;

        const float thickness = 0.4f;
        Box("Surface", root, Vector3.zero, new Vector3(length, thickness, width), surface, surfacePM, true);
        if (rails)
        {
            const float railH = 0.8f;
            float y = thickness * 0.5f + railH * 0.5f;
            float z = width * 0.5f + 0.1f;
            Box("Rail_Left", root, new Vector3(0f, y, z), new Vector3(length, railH, 0.2f), railMat, railPM, true);
            Box("Rail_Right", root, new Vector3(0f, y, -z), new Vector3(length, railH, 0.2f), railMat, railPM, true);
            Box("EndCap_Top", root, new Vector3(-length * 0.5f - 0.1f, y, 0f), new Vector3(0.2f, railH, width + 0.4f), railMat, railPM, true);
        }
        return root;
    }

    static void Pillar(Transform parent, Vector3 basePos, float height, Material mat)
    {
        Box("Pillar", parent, new Vector3(basePos.x, height * 0.5f, basePos.z), new Vector3(0.5f, height, 0.5f), mat, null);
    }

    static GameObject PlacePrefab(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot, string name)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        return go;
    }

    static Light MakeLight(string name, Transform parent, LightType type, Vector3 pos, Color color, float intensity,
                           float range, LightShadows shadows, float shadowStrength, Vector3? lookAt = null,
                           float spotAngle = 30f, float innerSpotAngle = 20f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        if (lookAt.HasValue) go.transform.LookAt(lookAt.Value);
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows;
        l.shadowStrength = shadowStrength;
        if (type == LightType.Spot)
        {
            l.spotAngle = spotAngle;
            l.innerSpotAngle = innerSpotAngle;
        }
        return l;
    }

    static void Label(Transform parent, string text, Vector3 pos, Color color)
    {
        var go = new GameObject("Label_" + text.Split('\n')[0]);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = 0.06f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font != null)
        {
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        go.AddComponent<Billboard>();
    }

    static void AddScenesToBuildSettings(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(s => s.path == path)) list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // =====================================================================
    // PREFABS
    // =====================================================================
    static GameObject MakePhysicsPrefab(string name, PrimitiveType type, Vector3 scale, Material mat, PhysicsMaterial pm,
                                        float mass, float linearDamping, float angularDamping)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.GetComponent<Collider>().sharedMaterial = pm;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = linearDamping;
        rb.angularDamping = angularDamping;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject MakeGlowOrbPrefab(LabAssets a)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "P_GlowOrb";
        go.transform.localScale = Vector3.one * 0.45f;
        go.GetComponent<Renderer>().sharedMaterial = a.emissive;
        go.GetComponent<Collider>().sharedMaterial = a.metal;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        var lightGO = new GameObject("OrbLight");
        lightGO.transform.SetParent(go.transform, false);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.3f, 1f, 0.5f);
        l.range = 2.5f;
        l.intensity = 1.5f;
        l.shadows = LightShadows.None;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/P_GlowOrb.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    /// <summary>Saving a modified prefab INSTANCE as a new asset creates a Prefab Variant of the base prefab.</summary>
    static GameObject MakeVariant(GameObject basePrefab, string name, Material mat, Vector3 scale)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
        inst.name = name;
        inst.transform.localScale = scale;
        inst.GetComponent<Renderer>().sharedMaterial = mat;
        GameObject variant = PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(inst);
        return variant;
    }

    // =====================================================================
    // MATERIALS
    // =====================================================================
    static Pipeline CurrentPipeline
    {
        get
        {
            RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
            if (rp == null) return Pipeline.BuiltIn;
            string n = rp.GetType().Name;
            if (n.Contains("HD")) return Pipeline.HDRP;
            return Pipeline.URP;
        }
    }

    static Shader FindShader(params string[] names)
    {
        foreach (string n in names)
        {
            Shader s = Shader.Find(n);
            if (s != null) return s;
        }
        return Shader.Find("Standard");
    }

    static Shader LitShader()
    {
        switch (CurrentPipeline)
        {
            case Pipeline.URP: return FindShader("Universal Render Pipeline/Lit", "Standard");
            case Pipeline.HDRP: return FindShader("HDRP/Lit", "Standard");
            default: return FindShader("Standard");
        }
    }

    static void SetFloatIfExists(Material m, string prop, float value)
    {
        if (m.HasProperty(prop)) m.SetFloat(prop, value);
    }

    static Material MakeLit(string name, Color color, Texture2D tex, Vector2 tiling, float metallic, float smoothness,
                            Texture2D normalMap = null)
    {
        var m = new Material(LitShader()) { name = name };
        m.color = color;
        if (tex != null)
        {
            m.mainTexture = tex;
            m.mainTextureScale = tiling;
        }
        SetFloatIfExists(m, "_Metallic", metallic);
        SetFloatIfExists(m, "_Smoothness", smoothness);   // URP / HDRP
        SetFloatIfExists(m, "_Glossiness", smoothness);   // Built-in Standard
        if (normalMap != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normalMap);
            SetFloatIfExists(m, "_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
        }
        return SaveAsset(m, $"{MatDir}/{name}.mat");
    }

    static Material MakeEmissive(string name, Color baseColor, Color emission)
    {
        var m = new Material(LitShader()) { name = name };
        m.color = baseColor;
        SetFloatIfExists(m, "_Smoothness", 0.7f);
        SetFloatIfExists(m, "_Glossiness", 0.7f);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return SaveAsset(m, $"{MatDir}/{name}.mat");
    }

    static Material MakeTransparent(string name, Color color)
    {
        Material m;
        if (CurrentPipeline == Pipeline.URP)
        {
            m = new Material(FindShader("Universal Render Pipeline/Lit")) { name = name };
            m.color = color;
            m.SetFloat("_Surface", 1f);   // 0 = Opaque, 1 = Transparent
            m.SetFloat("_Blend", 0f);     // Alpha blending
            SetFloatIfExists(m, "_AlphaClip", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            SetFloatIfExists(m, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloatIfExists(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloatIfExists(m, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloatIfExists(m, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            SetFloatIfExists(m, "_ZWrite", 0f);
            SetFloatIfExists(m, "_Smoothness", 0.95f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (CurrentPipeline == Pipeline.HDRP)
        {
            m = new Material(LitShader()) { name = name };
            m.color = color;   // HDRP: set Surface Type = Transparent in the Inspector
        }
        else
        {
            m = new Material(FindShader("Legacy Shaders/Transparent/Specular", "Legacy Shaders/Transparent/Diffuse")) { name = name };
            m.color = color;
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", Color.white);
            SetFloatIfExists(m, "_Shininess", 0.6f);
        }
        return SaveAsset(m, $"{MatDir}/{name}.mat");
    }

    static Material MakeSpecular(string name, Color color, Color specular)
    {
        Material m;
        if (CurrentPipeline == Pipeline.URP)
        {
            m = new Material(FindShader("Universal Render Pipeline/Simple Lit")) { name = name };
            m.color = color;
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", specular);
            SetFloatIfExists(m, "_Smoothness", 0.8f);
            m.EnableKeyword("_SPECULAR_COLOR");
        }
        else if (CurrentPipeline == Pipeline.HDRP)
        {
            m = new Material(LitShader()) { name = name };
            m.color = color;
            SetFloatIfExists(m, "_Metallic", 1f);
        }
        else
        {
            m = new Material(FindShader("Legacy Shaders/Specular")) { name = name };
            m.color = color;
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", specular);
            SetFloatIfExists(m, "_Shininess", 0.15f);
        }
        return SaveAsset(m, $"{MatDir}/{name}.mat");
    }

    static Material MakeUnlit(string name, Color color)
    {
        Shader s;
        switch (CurrentPipeline)
        {
            case Pipeline.URP: s = FindShader("Universal Render Pipeline/Unlit"); break;
            case Pipeline.HDRP: s = FindShader("HDRP/Unlit"); break;
            default: s = FindShader("Unlit/Color"); break;
        }
        var m = new Material(s) { name = name };
        m.color = color;
        return SaveAsset(m, $"{MatDir}/{name}.mat");
    }

    static PhysicsMaterial MakePhysicsMaterial(string name, float dynamicFriction, float staticFriction, float bounciness,
                                               PhysicsMaterialCombine frictionCombine, PhysicsMaterialCombine bounceCombine)
    {
        var pm = new PhysicsMaterial(name)
        {
            dynamicFriction = dynamicFriction,
            staticFriction = staticFriction,
            bounciness = bounciness,
            frictionCombine = frictionCombine,
            bounceCombine = bounceCombine
        };
        return SaveAsset(pm, $"{PhysDir}/{name}.physicMaterial");
    }

    /// <summary>Creates the asset, or overwrites an existing one in place (keeps its GUID so references survive).</summary>
    static T SaveAsset<T>(T obj, string path) where T : Object
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(obj, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(obj);
            return existing;
        }
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    // =====================================================================
    // PROCEDURAL TEXTURES (tileable)
    // =====================================================================
    static Texture2D MakeTexture(string file, int size, System.Func<float, float, Color> pixel, bool normalMap = false)
    {
        string path = $"{TexDir}/{file}.png";
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = pixel((float)x / size, (float)y / size);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Application.dataPath + path.Substring("Assets".Length), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            if (normalMap) importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    static float Frac(float v) => v - Mathf.Floor(v);

    static Color CheckerPixel(float u, float v)
    {
        int cx = Mathf.FloorToInt(u * 8f), cy = Mathf.FloorToInt(v * 8f);
        float baseV = ((cx + cy) % 2 == 0) ? 0.78f : 0.55f;
        baseV += (Hash(cx, cy) - 0.5f) * 0.06f;
        float fu = Frac(u * 8f), fv = Frac(v * 8f);
        if (fu < 0.02f || fv < 0.02f) baseV *= 0.7f;
        return new Color(baseV, baseV, baseV * 1.02f, 1f);
    }

    // Bricks: 4 per row, 8 rows, alternate rows offset by half a brick
    const float MortarU = 0.05f, MortarV = 0.1f;

    static void BrickCell(float u, float v, out int col, out int row, out float fu, out float fv)
    {
        row = Mathf.FloorToInt(v * 8f);
        float bu = u * 4f + (row % 2) * 0.5f;
        col = Mathf.FloorToInt(bu) % 4;
        fu = Frac(bu);
        fv = Frac(v * 8f);
    }

    static float BrickHeight(float u, float v)
    {
        BrickCell(Frac(u), Frac(v), out _, out _, out float fu, out float fv);
        float dx = Mathf.Min(fu - MortarU, 1f - fu) / 4f;
        float dy = Mathf.Min(fv - MortarV, 1f - fv) / 8f;
        if (dx < 0f || dy < 0f) return 0f;
        return Mathf.Clamp01(Mathf.Min(dx, dy) / 0.008f);
    }

    static Color BrickPixel(float u, float v)
    {
        BrickCell(u, v, out int col, out int row, out float fu, out float fv);
        bool mortar = fu < MortarU || fv < MortarV;
        if (mortar) return new Color(0.72f, 0.7f, 0.66f);
        float h = Hash(col, row);
        float grain = (Hash(Mathf.FloorToInt(u * 256f), Mathf.FloorToInt(v * 256f)) - 0.5f) * 0.08f;
        return new Color(0.55f + h * 0.2f + grain, 0.22f + h * 0.08f + grain, 0.16f + grain, 1f);
    }

    static Color BrickNormalPixel(float u, float v)
    {
        const float e = 1f / 256f, strength = 0.012f;
        float dhdu = (BrickHeight(u + e, v) - BrickHeight(u - e, v)) / (2f * e);
        float dhdv = (BrickHeight(u, v + e) - BrickHeight(u, v - e)) / (2f * e);
        Vector3 n = new Vector3(-dhdu * strength, -dhdv * strength, 1f).normalized;
        return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
    }

    static Color WoodPixel(float u, float v)
    {
        float twoPi = Mathf.PI * 2f;
        float rings = 0.5f + 0.5f * Mathf.Sin((v * 10f + 0.12f * Mathf.Sin(u * twoPi * 2f)) * twoPi);
        float grain = 0.5f + 0.5f * Mathf.Sin(v * twoPi * 60f + Mathf.Sin(u * twoPi * 3f) * 2f);
        float t = rings * 0.7f + grain * 0.3f;
        Color dark = new Color(0.42f, 0.26f, 0.13f), light = new Color(0.74f, 0.53f, 0.32f);
        return Color.Lerp(dark, light, t);
    }

    static Color HazardPixel(float u, float v)
    {
        return Frac((u + v) * 4f) < 0.5f ? new Color(0.95f, 0.78f, 0.1f) : new Color(0.1f, 0.1f, 0.1f);
    }

    static Color BrushedPixel(float u, float v)
    {
        int row = Mathf.FloorToInt(v * 256f);
        float streak = (Hash(row, 7) - 0.5f) * 0.18f;
        float wave = Mathf.Sin(u * Mathf.PI * 2f * 3f + row * 0.1f) * 0.03f;
        float g = 0.62f + streak + wave;
        return new Color(g, g, g * 1.03f, 1f);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
