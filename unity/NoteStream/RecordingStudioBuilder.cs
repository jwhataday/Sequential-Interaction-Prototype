#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menu: Tools > Recording Studio > Build Studio Around Main Camera.
/// Builds a vocal isolation booth around the Main Camera (the singer's head) and a recording-studio
/// control room on the other side of the booth window, from simple shapes, materials and lights.
/// Ctrl/Cmd+Z undoes it; Tools > Recording Studio > Remove Studio deletes it.
/// </summary>
public static class RecordingStudioBuilder
{
    const string RootName = "Recording Studio";
    const string MaterialFolder = "Assets/RecordingStudio/Materials";

    // Sizes in meters. The singer stands at (0, 0, 0) on the booth floor and faces +Z, toward the window.
    const float HeadHeight = 1.65f;
    const float BoothHalfWidth = 1.6f, BoothBack = -1.6f, BoothFront = 1.4f, BoothHeight = 2.6f;
    const float SharedWallEnd = 1.8f; // control-room face of the wall with the window
    const float RoomHalfWidth = 4.6f, RoomBack = 8.4f, RoomHeight = 3.2f;
    const float WindowHalfWidth = 1.05f, WindowBottom = 0.95f, WindowTop = 2.1f;
    const float Wall = 0.15f;

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
    static System.Random rng;
    static Shader litShader;
    static bool isUrp, isHdrp;

    // ================================================================== Menu
    [MenuItem("Tools/Recording Studio/Build Studio Around Main Camera")]
    public static void Build()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Recording Studio",
                "No camera tagged MainCamera was found.\n\nSelect your player's camera, set its Tag (top of the Inspector) to MainCamera, and try again.", "OK");
            return;
        }

        Remove();
        cache.Clear();
        rng = new System.Random(1979);
        FindLitShader();

        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;

        GameObject rootGo = new GameObject(RootName);
        Transform root = rootGo.transform;
        root.SetPositionAndRotation(cam.transform.position - Vector3.up * HeadHeight, Quaternion.LookRotation(forward.normalized, Vector3.up));

        BuildBooth(root);
        BuildWindowWall(root);
        BuildControlRoom(root);
        BuildLights(root);

        foreach (Transform t in rootGo.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);

        Undo.RegisterCreatedObjectUndo(rootGo, "Build Recording Studio");
        SetUpSceneLighting(root);
        AlignNoteSpawner(root, cam);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(rootGo.scene);
        Selection.activeGameObject = rootGo;
        Debug.Log("Recording Studio built. Press Play to try it. Cmd/Ctrl+Z undoes it.");
    }

    [MenuItem("Tools/Recording Studio/Remove Studio")]
    public static void Remove()
    {
        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);
    }

    // ================================================================== Booth
    static void BuildBooth(Transform root)
    {
        Transform booth = Group(root, "Isolation Booth");
        float W = BoothHalfWidth;
        float depth = BoothFront - BoothBack;
        float midZ = (BoothFront + BoothBack) * 0.5f;

        Material wall = Mat("Booth Wall", new Color(0.13f, 0.12f, 0.14f), 0.1f);
        Material wood = Mat("Wood Warm", new Color(0.45f, 0.27f, 0.14f), 0.4f);
        Material dark = Mat("Felt Dark", new Color(0.05f, 0.05f, 0.06f), 0f);

        // Shell
        Box(booth, "Floor", new Vector3(0f, -0.05f, midZ), new Vector3(2f * W, 0.1f, depth), Mat("Booth Carpet", new Color(0.09f, 0.08f, 0.1f), 0f), true);
        Box(booth, "Ceiling", new Vector3(0f, BoothHeight + 0.05f, midZ - Wall * 0.5f), new Vector3(2f * W + 2f * Wall, 0.1f, depth + Wall), Mat("Ceiling", new Color(0.06f, 0.06f, 0.07f), 0f), true);
        Box(booth, "Wall Left", new Vector3(-W - Wall * 0.5f, BoothHeight * 0.5f, midZ - Wall * 0.5f), new Vector3(Wall, BoothHeight, depth + Wall), wall, true);
        Box(booth, "Wall Right", new Vector3(W + Wall * 0.5f, BoothHeight * 0.5f, midZ - Wall * 0.5f), new Vector3(Wall, BoothHeight, depth + Wall), wall, true);
        Box(booth, "Wall Back", new Vector3(0f, BoothHeight * 0.5f, BoothBack - Wall * 0.5f), new Vector3(2f * W + 2f * Wall, BoothHeight, Wall), wall, true);

        // Acoustic foam: wedge tiles in a charcoal / wine checkerboard
        Material foamA = Mat("Foam Charcoal", new Color(0.1f, 0.1f, 0.12f), 0f);
        Material foamB = Mat("Foam Wine", new Color(0.32f, 0.05f, 0.09f), 0f);
        FoamWall(booth, "Foam Left", new Vector3(-W, 0.35f, BoothBack), Vector3.forward, Vector3.right, 6, 4, 0.5f, foamA, foamB);
        FoamWall(booth, "Foam Right", new Vector3(W, 0.35f, BoothBack), Vector3.forward, Vector3.left, 6, 4, 0.5f, foamA, foamB);
        FoamWall(booth, "Foam Back", new Vector3(-W, 0.35f, BoothBack), Vector3.right, Vector3.forward, 3, 4, 0.5f, foamA, foamB);

        // Door (back wall, behind the singer)
        Box(booth, "Door", new Vector3(0.7f, 1.0f, BoothBack + 0.025f), new Vector3(0.9f, 2.0f, 0.05f), wood);
        Box(booth, "Door Window", new Vector3(0.7f, 1.5f, BoothBack + 0.055f), new Vector3(0.3f, 0.5f, 0.01f), Glass());
        Box(booth, "Door Handle", new Vector3(0.38f, 1.0f, BoothBack + 0.07f), new Vector3(0.12f, 0.025f, 0.03f), Mat("Chrome", new Color(0.8f, 0.8f, 0.82f), 0.9f, 1f));

        // Wood slats on each side of the window, on dark felt
        for (int side = -1; side <= 1; side += 2)
        {
            Box(booth, "Slat Backing", new Vector3(side * 1.35f, 1.3f, BoothFront - 0.005f), new Vector3(0.52f, 2.1f, 0.01f), dark);
            for (int i = 0; i < 4; i++)
                Box(booth, "Wood Slat", new Vector3(side * (WindowHalfWidth + 0.12f + i * 0.13f), 1.3f, BoothFront - 0.03f), new Vector3(0.07f, 2.1f, 0.04f), wood);
        }

        // "RECORDING" light above the window
        Box(booth, "Recording Sign", new Vector3(0f, 2.33f, BoothFront - 0.04f), new Vector3(0.82f, 0.16f, 0.08f), Mat("Sign Backing", new Color(0.04f, 0.04f, 0.05f), 0.6f));
        PixelText(booth, "Recording Sign Letters", "RECORDING", new Vector3(0f, 2.33f, BoothFront - 0.085f), 0.013f, 0.012f,
            Mat("Sign Red", new Color(0.6f, 0.05f, 0.05f), 0.5f, 0f, new Color(2.4f, 0.12f, 0.1f)));

        // Purple LED strips along the top of the walls
        Material ledPurple = Mat("LED Purple", new Color(0.35f, 0.12f, 0.6f), 0.5f, 0f, new Color(0.9f, 0.3f, 2.0f));
        Box(booth, "LED Strip Left", new Vector3(-W + 0.1f, BoothHeight - 0.03f, midZ), new Vector3(0.03f, 0.03f, depth), ledPurple);
        Box(booth, "LED Strip Right", new Vector3(W - 0.1f, BoothHeight - 0.03f, midZ), new Vector3(0.03f, 0.03f, depth), ledPurple);
        Box(booth, "LED Strip Back", new Vector3(0f, BoothHeight - 0.03f, BoothBack + 0.1f), new Vector3(2f * W, 0.03f, 0.03f), ledPurple);

        // Ceiling light
        Cyl(booth, "Ceiling Light", new Vector3(0f, BoothHeight - 0.01f, -0.1f), 0.35f, 0.02f, LampWarm());

        BuildBoothProps(booth);
    }

    static void BuildBoothProps(Transform booth)
    {
        // Layered rug
        Box(booth, "Rug Border", new Vector3(0f, 0.004f, 0.1f), new Vector3(1.8f, 0.008f, 1.4f), Mat("Rug Gold", new Color(0.8f, 0.55f, 0.18f), 0f));
        Box(booth, "Rug", new Vector3(0f, 0.008f, 0.1f), new Vector3(1.64f, 0.008f, 1.24f), Mat("Rug Red", new Color(0.5f, 0.1f, 0.08f), 0f));
        Box(booth, "Rug Center", new Vector3(0f, 0.012f, 0.1f), new Vector3(0.9f, 0.008f, 0.6f), Mat("Rug Navy", new Color(0.07f, 0.09f, 0.22f), 0f));

        Material metal = Mat("Metal Black", new Color(0.05f, 0.05f, 0.06f), 0.6f, 0.7f);
        Material chrome = Mat("Chrome", new Color(0.8f, 0.8f, 0.82f), 0.9f, 1f);

        // Mic stand with a boom arm reaching in front of the singer
        Vector3 foot = new Vector3(0.45f, 0f, 0.65f);
        Vector3 poleTop = foot + new Vector3(0f, 1.32f, 0f);
        Vector3 micPos = new Vector3(0f, 1.42f, 0.36f);
        Vector3 boomEnd = micPos + new Vector3(0.03f, -0.1f, 0.02f);
        Cyl(booth, "Mic Stand Base", foot + new Vector3(0f, 0.015f, 0f), 0.34f, 0.03f, metal);
        CylBetween(booth, "Mic Stand Pole", foot, poleTop, 0.025f, metal);
        CylBetween(booth, "Mic Boom", poleTop, boomEnd, 0.02f, metal);
        Vector3 counter = poleTop + (poleTop - boomEnd) * 0.35f;
        CylBetween(booth, "Mic Boom Back", poleTop, counter, 0.02f, metal);
        Cyl(booth, "Counterweight", counter, 0.06f, 0.08f, chrome);

        // Large-diaphragm condenser mic in a shock mount
        Cyl(booth, "Microphone Body", micPos, 0.055f, 0.16f, Mat("Mic Gold", new Color(0.85f, 0.65f, 0.32f), 0.75f, 1f));
        Sphere(booth, "Microphone Grille", micPos + new Vector3(0f, 0.1f, 0f), new Vector3(0.058f, 0.085f, 0.058f), Mat("Mic Grille", new Color(0.6f, 0.6f, 0.62f), 0.45f, 1f));
        Cyl(booth, "Shock Mount Ring Top", micPos + new Vector3(0f, 0.04f, 0f), 0.085f, 0.008f, metal);
        Cyl(booth, "Shock Mount Ring Bottom", micPos + new Vector3(0f, -0.06f, 0f), 0.085f, 0.008f, metal);

        // Pop filter between mic and singer, on a gooseneck
        Vector3 popPos = new Vector3(0f, 1.5f, 0.24f);
        Prim(PrimitiveType.Cylinder, booth, "Pop Filter", popPos, new Vector3(0.16f, 0.002f, 0.16f), Quaternion.Euler(90f, 0f, 0f),
            Mat("Pop Filter Mesh", new Color(0.02f, 0.02f, 0.02f, 0.6f), 0.1f, 0f, null, true), false);
        CylBetween(booth, "Pop Filter Gooseneck", foot + new Vector3(0f, 1.15f, 0f), popPos + new Vector3(0.08f, 0f, 0f), 0.01f, metal);

        // Music stand with a lyric sheet, turned toward the singer
        Vector3 standPos = new Vector3(-0.6f, 0f, 0.5f);
        Vector3 toSinger = -standPos;
        toSinger.y = 0f;
        Transform stand = Group(booth, "Music Stand", standPos, Quaternion.LookRotation(toSinger.normalized));
        Cyl(stand, "Base", new Vector3(0f, 0.01f, 0f), 0.3f, 0.02f, metal);
        Cyl(stand, "Pole", new Vector3(0f, 0.55f, 0f), 0.02f, 1.1f, metal);
        Transform desk = Group(stand, "Desk", new Vector3(0f, 1.15f, 0f), Quaternion.Euler(-20f, 0f, 0f));
        Box(desk, "Tray", Vector3.zero, new Vector3(0.5f, 0.35f, 0.012f), metal);
        Box(desk, "Ledge", new Vector3(0f, -0.17f, 0.025f), new Vector3(0.5f, 0.02f, 0.05f), metal);
        Box(desk, "Lyric Sheet", new Vector3(0f, 0.01f, 0.008f), new Vector3(0.21f, 0.29f, 0.002f), Mat("Paper", new Color(0.92f, 0.91f, 0.86f), 0.1f));
        Material ink = Mat("Ink", new Color(0.25f, 0.25f, 0.28f), 0.1f);
        for (int i = 0; i < 9; i++)
            Box(desk, "Lyric Line", new Vector3(-0.01f + (i % 3) * 0.005f, 0.11f - i * 0.025f, 0.0095f), new Vector3(0.15f - (i % 4) * 0.015f, 0.006f, 0.001f), ink);

        // Stool behind the singer
        Vector3 stool = new Vector3(0.8f, 0f, -0.95f);
        Cyl(booth, "Stool Base", stool + new Vector3(0f, 0.01f, 0f), 0.42f, 0.02f, metal);
        Cyl(booth, "Stool Post", stool + new Vector3(0f, 0.35f, 0f), 0.04f, 0.7f, chrome);
        Cyl(booth, "Stool Foot Ring", stool + new Vector3(0f, 0.25f, 0f), 0.32f, 0.015f, chrome);
        Cyl(booth, "Stool Seat", stool + new Vector3(0f, 0.72f, 0f), 0.36f, 0.06f, Mat("Leather Black", new Color(0.04f, 0.04f, 0.04f), 0.55f));
    }

    static void FoamWall(Transform parent, string name, Vector3 start, Vector3 along, Vector3 normal, int cols, int rows, float tile, Material a, Material b)
    {
        Transform g = Group(parent, name);
        Quaternion facing = Quaternion.LookRotation(normal, Vector3.up); // local x = along the wall, y = up, z = out of the wall
        float spacing = tile / 4f;
        float wedge = spacing / 1.414f; // a square bar turned 45 degrees is one spacing wide

        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                Vector3 center = start + along * ((c + 0.5f) * tile) + Vector3.up * ((r + 0.5f) * tile);
                bool horizontal = (c + r) % 2 == 0;
                Material m = horizontal ? a : b;

                Box(g, "Foam Backing", center + normal * 0.01f, new Vector3(tile * 0.98f, tile * 0.98f, 0.02f), facing, m);
                for (int k = 0; k < 4; k++)
                {
                    float offset = -tile * 0.5f + (k + 0.5f) * spacing;
                    Vector3 pos = center + normal * 0.02f + (horizontal ? Vector3.up * offset : along * offset);
                    if (horizontal)
                        Box(g, "Foam Wedge", pos, new Vector3(tile * 0.96f, wedge, wedge), facing * Quaternion.Euler(45f, 0f, 0f), m);
                    else
                        Box(g, "Foam Wedge", pos, new Vector3(wedge, tile * 0.96f, wedge), facing * Quaternion.Euler(0f, 45f, 0f), m);
                }
            }
        }
    }

    // ================================================================== Wall with the window
    static void BuildWindowWall(Transform root)
    {
        Transform g = Group(root, "Booth Window Wall");
        Material wall = Mat("Booth Wall", new Color(0.13f, 0.12f, 0.14f), 0.1f);
        Material wood = Mat("Wood Warm", new Color(0.45f, 0.27f, 0.14f), 0.4f);
        float t = SharedWallEnd - BoothFront;
        float z = (BoothFront + SharedWallEnd) * 0.5f;
        float outer = RoomHalfWidth + Wall;
        float sideWidth = outer - WindowHalfWidth;

        Box(g, "Wall Left Of Window", new Vector3(-(WindowHalfWidth + sideWidth * 0.5f), RoomHeight * 0.5f, z), new Vector3(sideWidth, RoomHeight, t), wall, true);
        Box(g, "Wall Right Of Window", new Vector3(WindowHalfWidth + sideWidth * 0.5f, RoomHeight * 0.5f, z), new Vector3(sideWidth, RoomHeight, t), wall, true);
        Box(g, "Wall Below Window", new Vector3(0f, WindowBottom * 0.5f, z), new Vector3(2f * WindowHalfWidth, WindowBottom, t), wall, true);
        Box(g, "Wall Above Window", new Vector3(0f, (WindowTop + RoomHeight) * 0.5f, z), new Vector3(2f * WindowHalfWidth, RoomHeight - WindowTop, t), wall, true);

        // Wooden lining of the opening, and a sill on the booth side
        float h = WindowTop - WindowBottom;
        Box(g, "Window Lining Bottom", new Vector3(0f, WindowBottom + 0.015f, z), new Vector3(2f * WindowHalfWidth, 0.03f, t), wood);
        Box(g, "Window Lining Top", new Vector3(0f, WindowTop - 0.015f, z), new Vector3(2f * WindowHalfWidth, 0.03f, t), wood);
        Box(g, "Window Lining Left", new Vector3(-WindowHalfWidth + 0.015f, (WindowBottom + WindowTop) * 0.5f, z), new Vector3(0.03f, h, t), wood);
        Box(g, "Window Lining Right", new Vector3(WindowHalfWidth - 0.015f, (WindowBottom + WindowTop) * 0.5f, z), new Vector3(0.03f, h, t), wood);
        Box(g, "Window Sill", new Vector3(0f, WindowBottom - 0.02f, BoothFront - 0.05f), new Vector3(2f * WindowHalfWidth + 0.12f, 0.04f, 0.12f), wood);

        // Double glazing; the control-room pane is tilted, as in real studios
        if (!isHdrp)
        {
            Box(g, "Glass Booth Side", new Vector3(0f, (WindowBottom + WindowTop) * 0.5f, BoothFront + 0.06f), new Vector3(2f * WindowHalfWidth - 0.06f, h - 0.06f, 0.01f), Glass());
            Box(g, "Glass Control Room Side", new Vector3(0f, (WindowBottom + WindowTop) * 0.5f, SharedWallEnd - 0.08f), new Vector3(2f * WindowHalfWidth - 0.06f, h - 0.08f, 0.01f), Quaternion.Euler(-5f, 0f, 0f), Glass());
        }
    }

    // ================================================================== Control room
    static void BuildControlRoom(Transform root)
    {
        Transform room = Group(root, "Control Room");
        float depth = RoomBack - SharedWallEnd;
        float midZ = (RoomBack + SharedWallEnd) * 0.5f;

        Material wall = Mat("Control Room Wall", new Color(0.17f, 0.15f, 0.16f), 0.1f);
        Material walnut = Mat("Walnut", new Color(0.22f, 0.13f, 0.08f), 0.45f);
        Material black = Mat("Black Matte", new Color(0.03f, 0.03f, 0.035f), 0.2f);
        Material metal = Mat("Metal Black", new Color(0.05f, 0.05f, 0.06f), 0.6f, 0.7f);
        Material chrome = Mat("Chrome", new Color(0.8f, 0.8f, 0.82f), 0.9f, 1f);
        Material[] oak =
        {
            Mat("Oak A", new Color(0.52f, 0.34f, 0.19f), 0.35f),
            Mat("Oak B", new Color(0.46f, 0.29f, 0.15f), 0.35f),
            Mat("Oak C", new Color(0.58f, 0.39f, 0.22f), 0.35f),
        };

        // Shell: plank floor, ceiling, walls
        int planks = Mathf.CeilToInt(2f * RoomHalfWidth / 0.2f);
        for (int i = 0; i < planks; i++)
            Box(room, "Floor Plank", new Vector3(-RoomHalfWidth + (i + 0.5f) * 0.2f, -0.05f, midZ), new Vector3(0.198f, 0.1f, depth), oak[rng.Next(oak.Length)], true);
        Box(room, "Ceiling", new Vector3(0f, RoomHeight + 0.05f, midZ), new Vector3(2f * RoomHalfWidth + 2f * Wall, 0.1f, depth + Wall), Mat("Ceiling", new Color(0.06f, 0.06f, 0.07f), 0f), true);
        Box(room, "Wall Left", new Vector3(-RoomHalfWidth - Wall * 0.5f, RoomHeight * 0.5f, midZ), new Vector3(Wall, RoomHeight, depth), wall, true);
        Box(room, "Wall Right", new Vector3(RoomHalfWidth + Wall * 0.5f, RoomHeight * 0.5f, midZ), new Vector3(Wall, RoomHeight, depth), wall, true);
        Box(room, "Wall Back", new Vector3(0f, RoomHeight * 0.5f, RoomBack + Wall * 0.5f), new Vector3(2f * RoomHalfWidth + 2f * Wall, RoomHeight, Wall), wall, true);

        // Rug
        Box(room, "Rug Border", new Vector3(0f, 0.004f, 5.6f), new Vector3(4.2f, 0.008f, 3.6f), Mat("Rug Orange", new Color(0.85f, 0.4f, 0.12f), 0f));
        Box(room, "Rug", new Vector3(0f, 0.008f, 5.6f), new Vector3(3.9f, 0.008f, 3.3f), Mat("Rug Navy", new Color(0.07f, 0.09f, 0.22f), 0f));

        BuildConsole(room, walnut, black, metal);
        BuildSpeakers(room, black, chrome);
        BuildCouch(room);
        BuildBackWall(room, oak, walnut);
        BuildSideWalls(room, black, metal, walnut);

        // Pendant lamps over the console
        for (int i = -1; i <= 1; i++)
        {
            Vector3 p = new Vector3(i * 1.4f, 2.5f, 4.8f);
            CylBetween(room, "Pendant Cord", new Vector3(p.x, RoomHeight, p.z), p + new Vector3(0f, 0.11f, 0f), 0.01f, black);
            Cyl(room, "Pendant Shade", p, 0.32f, 0.22f, metal);
            Cyl(room, "Pendant Bulb", p + new Vector3(0f, -0.115f, 0f), 0.28f, 0.01f, LampWarm());
        }
    }

    static void BuildConsole(Transform room, Material walnut, Material black, Material metal)
    {
        Transform console = Group(room, "Mixing Console", new Vector3(0f, 0f, 3.6f), Quaternion.identity);
        Box(console, "Plinth", new Vector3(0f, 0.05f, 0.05f), new Vector3(2.7f, 0.1f, 0.85f), black, true);
        Box(console, "Desk", new Vector3(0f, 0.47f, 0f), new Vector3(2.8f, 0.74f, 1.0f), walnut, true);
        Box(console, "Desk LED", new Vector3(0f, 0.09f, -0.44f), new Vector3(2.6f, 0.02f, 0.02f),
            Mat("LED Blue", new Color(0.1f, 0.2f, 0.6f), 0.5f, 0f, new Color(0.25f, 0.6f, 2.2f)));

        // Sloped control surface, higher toward the window
        Transform surface = Group(console, "Console Surface", new Vector3(0f, 0.87f, 0f), Quaternion.Euler(10f, 0f, 0f));
        Box(surface, "Surface", Vector3.zero, new Vector3(2.6f, 0.05f, 0.95f), Mat("Console Black", new Color(0.06f, 0.06f, 0.07f), 0.5f));
        Material fader = Mat("Fader Grey", new Color(0.75f, 0.75f, 0.75f), 0.5f);
        Material[] knobs =
        {
            Mat("Knob Red", new Color(0.85f, 0.12f, 0.1f), 0.5f),
            Mat("Knob Blue", new Color(0.1f, 0.35f, 0.9f), 0.5f),
            Mat("Knob Yellow", new Color(0.95f, 0.75f, 0.1f), 0.5f),
        };
        Material meterGreen = Mat("Meter Green", new Color(0.1f, 0.5f, 0.1f), 0.5f, 0f, new Color(0.3f, 1.8f, 0.3f));
        Material meterYellow = Mat("Meter Yellow", new Color(0.5f, 0.4f, 0.05f), 0.5f, 0f, new Color(1.8f, 1.4f, 0.2f));
        for (int i = 0; i < 24; i++)
        {
            float x = -1.15f + i * 0.1f;
            Box(surface, "Fader", new Vector3(x, 0.04f, 0.18f + (float)rng.NextDouble() * 0.18f), new Vector3(0.035f, 0.025f, 0.03f), fader);
            for (int k = 0; k < 3; k++)
                Cyl(surface, "Knob", new Vector3(x, 0.04f, -0.05f - k * 0.11f), 0.03f, 0.03f, knobs[k]);
            Box(surface, "Meter", new Vector3(x, 0.03f, -0.38f), new Vector3(0.02f, 0.01f, 0.03f), meterGreen);
            if (rng.NextDouble() > 0.4)
                Box(surface, "Meter Peak", new Vector3(x, 0.03f, -0.415f), new Vector3(0.02f, 0.01f, 0.03f), meterYellow);
        }

        // Computer screens (seen from behind by the singer) and desk speakers
        Material screen = Mat("Screen", new Color(0.02f, 0.03f, 0.06f), 0.8f, 0f, new Color(0.1f, 0.25f, 0.6f));
        for (int side = -1; side <= 1; side += 2)
        {
            Box(console, "Screen Stand", new Vector3(side * 0.5f, 0.98f, -0.42f), new Vector3(0.05f, 0.25f, 0.05f), metal);
            Box(console, "Screen", new Vector3(side * 0.5f, 1.15f, -0.42f), new Vector3(0.85f, 0.48f, 0.035f), black);
            Box(console, "Screen Display", new Vector3(side * 0.5f, 1.15f, -0.4f), new Vector3(0.8f, 0.43f, 0.002f), screen);
            Box(console, "Desk Speaker", new Vector3(side * 1.25f, 1.05f, -0.25f), new Vector3(0.2f, 0.32f, 0.24f), black);
        }

        // Engineer's chair
        Transform chair = Group(room, "Engineer Chair", new Vector3(0.1f, 0f, 4.7f), Quaternion.Euler(0f, 8f, 0f));
        Cyl(chair, "Base", new Vector3(0f, 0.03f, 0f), 0.6f, 0.04f, metal);
        Cyl(chair, "Post", new Vector3(0f, 0.27f, 0f), 0.05f, 0.44f, metal);
        Box(chair, "Seat", new Vector3(0f, 0.5f, 0f), new Vector3(0.5f, 0.1f, 0.5f), black);
        Box(chair, "Back", new Vector3(0f, 0.88f, 0.25f), new Vector3(0.48f, 0.62f, 0.08f), black);
    }

    static void BuildSpeakers(Transform room, Material black, Material chrome)
    {
        Material cone = Mat("Speaker Cone", new Color(0.08f, 0.08f, 0.09f), 0.3f);
        Vector3 target = new Vector3(0f, 0f, SharedWallEnd);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 pos = new Vector3(side * 3.3f, 0f, 7.5f);
            Transform s = Group(room, side < 0 ? "Speaker Left" : "Speaker Right", pos, Quaternion.LookRotation(pos - target)); // front (-Z) faces the booth
            Box(s, "Cabinet", new Vector3(0f, 0.62f, 0f), new Vector3(0.46f, 1.24f, 0.46f), black, true);
            float[] heights = { 0.38f, 0.78f };
            foreach (float y in heights)
            {
                Prim(PrimitiveType.Cylinder, s, "Woofer Ring", new Vector3(0f, y, -0.232f), new Vector3(0.33f, 0.004f, 0.33f), Quaternion.Euler(90f, 0f, 0f), chrome, false);
                Prim(PrimitiveType.Cylinder, s, "Woofer", new Vector3(0f, y, -0.238f), new Vector3(0.29f, 0.006f, 0.29f), Quaternion.Euler(90f, 0f, 0f), cone, false);
            }
            Prim(PrimitiveType.Cylinder, s, "Tweeter", new Vector3(0f, 1.08f, -0.236f), new Vector3(0.08f, 0.006f, 0.08f), Quaternion.Euler(90f, 0f, 0f), chrome, false);
        }
    }

    static void BuildCouch(Transform room)
    {
        Transform couch = Group(room, "Couch", new Vector3(0f, 0f, 7.85f), Quaternion.identity);
        Material leather = Mat("Leather Cognac", new Color(0.45f, 0.2f, 0.08f), 0.5f);
        Material cushion = Mat("Cushion Cognac", new Color(0.52f, 0.25f, 0.1f), 0.45f);
        Box(couch, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(2.4f, 0.3f, 0.9f), leather, true);
        for (int i = -1; i <= 1; i++)
            Box(couch, "Seat Cushion", new Vector3(i * 0.68f, 0.42f, -0.05f), new Vector3(0.66f, 0.14f, 0.75f), cushion);
        Box(couch, "Back", new Vector3(0f, 0.62f, 0.34f), new Vector3(2.4f, 0.55f, 0.22f), leather);
        Box(couch, "Arm Left", new Vector3(-1.1f, 0.45f, 0f), new Vector3(0.2f, 0.4f, 0.9f), leather);
        Box(couch, "Arm Right", new Vector3(1.1f, 0.45f, 0f), new Vector3(0.2f, 0.4f, 0.9f), leather);
        Box(couch, "Pillow", new Vector3(-0.75f, 0.66f, 0.17f), new Vector3(0.38f, 0.36f, 0.12f), Quaternion.Euler(-12f, 8f, 6f), Mat("Pillow Mustard", new Color(0.85f, 0.6f, 0.12f), 0.1f));
        Box(couch, "Pillow", new Vector3(0.78f, 0.66f, 0.17f), new Vector3(0.38f, 0.36f, 0.12f), Quaternion.Euler(-12f, -10f, -5f), Mat("Pillow Teal", new Color(0.05f, 0.45f, 0.45f), 0.1f));

        // Plants either side
        Material pot = Mat("Terracotta", new Color(0.65f, 0.3f, 0.18f), 0.2f);
        Material leafA = Mat("Leaves Dark", new Color(0.1f, 0.3f, 0.1f), 0.2f);
        Material leafB = Mat("Leaves Light", new Color(0.18f, 0.45f, 0.15f), 0.2f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 p = new Vector3(side * 1.75f, 0f, 8.05f);
            Cyl(room, "Plant Pot", p + new Vector3(0f, 0.2f, 0f), 0.35f, 0.4f, pot);
            Sphere(room, "Plant Leaves", p + new Vector3(0f, 0.75f, 0f), Vector3.one * 0.55f, leafA);
            Sphere(room, "Plant Leaves", p + new Vector3(0.13f, 0.98f, 0.04f), Vector3.one * 0.36f, leafB);
            Sphere(room, "Plant Leaves", p + new Vector3(-0.12f, 0.92f, -0.08f), Vector3.one * 0.4f, leafB);
        }
    }

    static void BuildBackWall(Transform room, Material[] oak, Material walnut)
    {
        // Wooden "skyline" diffusers on both sides of the neon sign
        Material[] woods = { oak[0], oak[1], oak[2], walnut };
        const float cell = 0.16f;
        for (int side = -1; side <= 1; side += 2)
        {
            Transform d = Group(room, side < 0 ? "Diffuser Left" : "Diffuser Right");
            float cx = side * 2.9f;
            for (int c = 0; c < 10; c++)
            {
                for (int r = 0; r < 10; r++)
                {
                    float blockDepth = 0.03f + (float)rng.NextDouble() * 0.15f;
                    Vector3 pos = new Vector3(cx + (c - 4.5f) * cell, 1.0f + r * cell, RoomBack - blockDepth * 0.5f);
                    Box(d, "Diffuser Block", pos, new Vector3(cell * 0.97f, cell * 0.97f, blockDepth), woods[rng.Next(woods.Length)]);
                }
            }
        }

        // Neon sign and an amber light cove along the top of the wall
        PixelText(room, "Neon Sign", "STUDIO", new Vector3(0f, 2.2f, RoomBack - 0.03f), 0.045f, 0.03f,
            Mat("Neon Pink", new Color(0.7f, 0.15f, 0.45f), 0.5f, 0f, new Color(2.5f, 0.35f, 1.6f)));
        Box(room, "LED Cove", new Vector3(0f, RoomHeight - 0.05f, RoomBack - 0.05f), new Vector3(2f * RoomHalfWidth, 0.03f, 0.03f),
            Mat("LED Amber", new Color(0.6f, 0.35f, 0.1f), 0.5f, 0f, new Color(2.0f, 0.9f, 0.3f)));
    }

    static void BuildSideWalls(Transform room, Material black, Material metal, Material walnut)
    {
        // Colorful fabric acoustic panels
        Material[] fabric =
        {
            Mat("Fabric Teal", new Color(0.06f, 0.32f, 0.34f), 0f),
            Mat("Fabric Mustard", new Color(0.7f, 0.5f, 0.12f), 0f),
            Mat("Fabric Rust", new Color(0.55f, 0.2f, 0.08f), 0f),
        };
        float[] zs = { 3.4f, 5.0f, 6.6f };
        for (int i = 0; i < zs.Length; i++)
        {
            Box(room, "Acoustic Panel", new Vector3(-RoomHalfWidth + 0.04f, 1.6f, zs[i]), new Vector3(0.08f, 1.2f, 1.1f), fabric[i]);
            Box(room, "Acoustic Panel", new Vector3(RoomHalfWidth - 0.04f, 1.6f, zs[i]), new Vector3(0.08f, 1.2f, 1.1f), fabric[(i + 1) % fabric.Length]);
        }

        // Equipment rack against the left wall, facing into the room
        Vector3 rackPos = new Vector3(-RoomHalfWidth + 0.35f, 0f, 4.3f);
        Transform rack = Group(room, "Equipment Rack", rackPos, Quaternion.LookRotation(Vector3.left)); // front (-Z) faces +X
        Box(rack, "Cabinet", new Vector3(0f, 0.6f, 0f), new Vector3(0.6f, 1.2f, 0.6f), black, true);
        Material silver = Mat("Rack Silver", new Color(0.6f, 0.6f, 0.62f), 0.6f, 0.8f);
        Material[] leds =
        {
            Mat("LED Green", new Color(0.1f, 0.5f, 0.1f), 0.5f, 0f, new Color(0.3f, 2f, 0.3f)),
            Mat("LED Red", new Color(0.5f, 0.05f, 0.05f), 0.5f, 0f, new Color(2f, 0.15f, 0.1f)),
            Mat("LED Blue", new Color(0.1f, 0.2f, 0.6f), 0.5f, 0f, new Color(0.25f, 0.6f, 2.2f)),
        };
        for (int u = 0; u < 6; u++)
        {
            float y = 0.22f + u * 0.16f;
            Box(rack, "Rack Unit", new Vector3(0f, y, -0.305f), new Vector3(0.52f, 0.13f, 0.02f), u % 2 == 0 ? silver : metal);
            for (int l = 0; l < 3; l++)
                Box(rack, "Rack LED", new Vector3(-0.2f + l * 0.05f, y + 0.03f, -0.318f), new Vector3(0.015f, 0.015f, 0.008f), leds[(u + l) % leds.Length]);
        }

        // Synth on a stand against the right wall, facing into the room
        Vector3 synthPos = new Vector3(RoomHalfWidth - 0.6f, 0f, 5.2f);
        Transform synth = Group(room, "Synth", synthPos, Quaternion.LookRotation(Vector3.right)); // front (-Z) faces -X
        Box(synth, "Stand Leg", new Vector3(-0.3f, 0.4f, 0f), new Vector3(0.05f, 0.85f, 0.05f), Quaternion.Euler(0f, 0f, 25f), metal);
        Box(synth, "Stand Leg", new Vector3(0.3f, 0.4f, 0f), new Vector3(0.05f, 0.85f, 0.05f), Quaternion.Euler(0f, 0f, -25f), metal);
        Box(synth, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(1.2f, 0.1f, 0.4f), black);
        Box(synth, "End Cheek", new Vector3(-0.62f, 0.86f, 0f), new Vector3(0.04f, 0.14f, 0.42f), walnut);
        Box(synth, "End Cheek", new Vector3(0.62f, 0.86f, 0f), new Vector3(0.04f, 0.14f, 0.42f), walnut);
        Box(synth, "White Keys", new Vector3(0f, 0.91f, -0.1f), new Vector3(1.1f, 0.02f, 0.16f), Mat("Keys White", new Color(0.9f, 0.9f, 0.88f), 0.6f));
        for (int w = 0; w < 21; w++)
            if (w % 7 != 2 && w % 7 != 6)
                Box(synth, "Black Key", new Vector3(-0.55f + (w + 1) * 0.05f, 0.925f, -0.13f), new Vector3(0.025f, 0.02f, 0.09f), black);
    }

    // ================================================================== Lights
    static void BuildLights(Transform root)
    {
        Transform lights = Group(root, "Lights");
        Color warm = new Color(1f, 0.78f, 0.55f);

        // Booth
        PointLight(lights, "Booth Key Light", new Vector3(0f, 2.4f, -0.1f), warm, 1.5f, 4.5f, true);
        PointLight(lights, "Booth Purple Left", new Vector3(-1.3f, 2.35f, -1.2f), new Color(0.6f, 0.25f, 1f), 1.0f, 3.2f);
        PointLight(lights, "Booth Blue Right", new Vector3(1.3f, 2.35f, -1.2f), new Color(0.3f, 0.45f, 1f), 0.8f, 3.2f);
        PointLight(lights, "Recording Sign Glow", new Vector3(0f, 2.3f, 1.15f), new Color(1f, 0.1f, 0.08f), 0.6f, 1.6f);

        // Control room
        for (int i = -1; i <= 1; i++)
            PointLight(lights, "Pendant Light", new Vector3(i * 1.4f, 2.3f, 4.8f), warm, 1.6f, 5f, i == 0);
        PointLight(lights, "Desk Glow", new Vector3(0f, 0.15f, 3.0f), new Color(0.2f, 0.45f, 1f), 1.2f, 2.5f);
        PointLight(lights, "Neon Glow", new Vector3(0f, 2.2f, 7.9f), new Color(1f, 0.3f, 0.7f), 1.5f, 4f);
        PointLight(lights, "Cove Left", new Vector3(-3f, 3.0f, 7.9f), new Color(1f, 0.6f, 0.25f), 0.8f, 4f);
        PointLight(lights, "Cove Right", new Vector3(3f, 3.0f, 7.9f), new Color(1f, 0.6f, 0.25f), 0.8f, 4f);
    }

    static void SetUpSceneLighting(Transform root)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.11f, 0.1f, 0.12f);

        // Sunlight shines straight through a closed room when it has no shadows, so turn it off.
        foreach (Light light in FindAll<Light>())
        {
            if (light.type == LightType.Directional && light.enabled && !light.transform.IsChildOf(root))
            {
                Undo.RecordObject(light, "Turn off sunlight");
                light.enabled = false;
                Debug.Log($"Recording Studio: turned off the directional light '{light.name}' (indoor scene). Re-enable it in its Inspector if you want it.", light);
            }
        }
    }

    /// <summary>Puts the notes' origin in the control room, so notes float through the window toward the singer.</summary>
    static void AlignNoteSpawner(Transform root, Camera cam)
    {
        NoteSpawner[] spawners = FindAll<NoteSpawner>();
        if (spawners.Length == 0)
            return;

        NoteSpawner s = spawners[0];
        Transform origin = s.origin != null ? s.origin : s.transform;
        Undo.RecordObject(origin, "Move note origin");
        origin.position = root.TransformPoint(new Vector3(0f, 1.75f, 6.2f));

        Undo.RecordObject(s, "Aim notes at the singer");
        s.directionMode = NoteSpawner.DirectionMode.TowardPlayer;
        if (s.player != null)
            s.playerAimOffset = cam.transform.position - s.player.position; // aim at the singer's head
        s.spreadAngle = Mathf.Min(s.spreadAngle, 12f);   // keep the stream inside the window
        s.spawnRadius = Mathf.Min(s.spawnRadius, 0.4f);
        EditorUtility.SetDirty(s);
        Debug.Log("Recording Studio: moved the note origin into the control room and aimed the notes at the singer.", s);
    }

    // ================================================================== Pixel letters (lit, so they glow like neon/LEDs)
    static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
    {
        { 'R', new[] { "1111.", "1...1", "1...1", "1111.", "1.1..", "1..1.", "1...1" } },
        { 'E', new[] { "11111", "1....", "1....", "1111.", "1....", "1....", "11111" } },
        { 'C', new[] { ".1111", "1....", "1....", "1....", "1....", "1....", ".1111" } },
        { 'O', new[] { ".111.", "1...1", "1...1", "1...1", "1...1", "1...1", ".111." } },
        { 'D', new[] { "1111.", "1...1", "1...1", "1...1", "1...1", "1...1", "1111." } },
        { 'I', new[] { "11111", "..1..", "..1..", "..1..", "..1..", "..1..", "11111" } },
        { 'N', new[] { "1...1", "11..1", "1.1.1", "1.1.1", "1..11", "1...1", "1...1" } },
        { 'G', new[] { ".1111", "1....", "1....", "1.111", "1...1", "1...1", ".1111" } },
        { 'S', new[] { ".1111", "1....", "1....", ".111.", "....1", "....1", "1111." } },
        { 'T', new[] { "11111", "..1..", "..1..", "..1..", "..1..", "..1..", "..1.." } },
        { 'U', new[] { "1...1", "1...1", "1...1", "1...1", "1...1", "1...1", ".111." } },
    };

    static void PixelText(Transform parent, string name, string text, Vector3 center, float pixel, float depth, Material mat)
    {
        Transform g = Group(parent, name, center, Quaternion.identity);
        float left = -(text.Length * 6 - 1) * pixel * 0.5f;
        float top = 7 * pixel * 0.5f;
        for (int c = 0; c < text.Length; c++)
        {
            if (!Glyphs.TryGetValue(char.ToUpperInvariant(text[c]), out string[] rows))
                continue;
            for (int r = 0; r < 7; r++)
            {
                string row = rows[r];
                int x = 0;
                while (x < 5)
                {
                    if (row[x] != '1') { x++; continue; }
                    int start = x;
                    while (x < 5 && row[x] == '1') x++;
                    int run = x - start;
                    Vector3 pos = new Vector3(left + (c * 6 + start + run * 0.5f) * pixel, top - (r + 0.5f) * pixel, 0f);
                    Box(g, "Pixel", pos, new Vector3(run * pixel - pixel * 0.15f, pixel * 0.85f, depth), mat);
                }
            }
        }
    }

    // ================================================================== Helpers
    static Transform Group(Transform parent, string name) => Group(parent, name, Vector3.zero, Quaternion.identity);

    static Transform Group(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPosition;
        t.localRotation = localRotation;
        return t;
    }

    static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material mat, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>()); // decoration must not block clicks
        return go;
    }

    static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material m, bool collider = false) =>
        Prim(PrimitiveType.Cube, p, n, pos, size, Quaternion.identity, m, collider);

    static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Quaternion rot, Material m) =>
        Prim(PrimitiveType.Cube, p, n, pos, size, rot, m, false);

    static GameObject Cyl(Transform p, string n, Vector3 pos, float diameter, float height, Material m) =>
        Prim(PrimitiveType.Cylinder, p, n, pos, new Vector3(diameter, height * 0.5f, diameter), Quaternion.identity, m, false);

    static GameObject Sphere(Transform p, string n, Vector3 pos, Vector3 size, Material m) =>
        Prim(PrimitiveType.Sphere, p, n, pos, size, Quaternion.identity, m, false);

    static GameObject CylBetween(Transform p, string n, Vector3 a, Vector3 b, float diameter, Material m)
    {
        Vector3 d = b - a;
        Quaternion rot = d.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.up, d.normalized) : Quaternion.identity;
        return Prim(PrimitiveType.Cylinder, p, n, (a + b) * 0.5f, new Vector3(diameter, d.magnitude * 0.5f, diameter), rot, m, false);
    }

    static Light PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range, bool shadows = false)
    {
        Light l = Group(parent, name, pos, Quaternion.identity).gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        return l;
    }

    static Material Glass() => Mat("Glass", new Color(0.7f, 0.85f, 0.9f, 0.1f), 0.95f, 0f, null, true);
    static Material LampWarm() => Mat("Lamp Warm", new Color(0.9f, 0.75f, 0.5f), 0.5f, 0f, new Color(2f, 1.5f, 0.9f));

    /// <summary>Active objects of a type in the open scene(s). Uses an API that isn't deprecated in any Unity version.</summary>
    static T[] FindAll<T>() where T : Component
    {
        List<T> found = new List<T>();
        foreach (T c in Resources.FindObjectsOfTypeAll<T>())
        {
            if (c != null && !EditorUtility.IsPersistent(c) && c.gameObject.scene.IsValid() && c.gameObject.activeInHierarchy)
                found.Add(c);
        }
        return found.ToArray();
    }

    static void FindLitShader()
    {
        RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
        string type = rp != null ? rp.GetType().Name : "";
        isHdrp = type.Contains("HDRenderPipeline");
        isUrp = type.Contains("Universal");
        string wanted = isHdrp ? "HDRP/Lit" : isUrp ? "Universal Render Pipeline/Lit" : "Standard";
        litShader = Shader.Find(wanted);
        if (litShader == null) litShader = Shader.Find("Standard");
        if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
    }

    /// <summary>Creates (or updates) a material asset in Assets/RecordingStudio/Materials, for Built-in, URP or HDRP.</summary>
    static Material Mat(string name, Color color, float smoothness, float metallic = 0f, Color? emission = null, bool transparent = false)
    {
        if (cache.TryGetValue(name, out Material cached))
            return cached;

        if (!AssetDatabase.IsValidFolder("Assets/RecordingStudio"))
            AssetDatabase.CreateFolder("Assets", "RecordingStudio");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/RecordingStudio", "Materials");

        string path = $"{MaterialFolder}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(litShader);
            AssetDatabase.CreateAsset(m, path);
        }
        else if (m.shader != litShader)
        {
            m.shader = litShader;
        }

        m.SetColor("_BaseColor", color);   // URP / HDRP
        m.SetColor("_Color", color);       // Built-in
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Glossiness", smoothness);
        m.SetFloat("_Metallic", metallic);

        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.SetColor("_EmissiveColor", emission.Value); // HDRP
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }

        if (transparent)
            MakeTransparent(m);

        EditorUtility.SetDirty(m);
        cache[name] = m;
        return m;
    }

    static void MakeTransparent(Material m)
    {
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_ZWrite", 0f);
        m.DisableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.Transparent;

        if (isUrp)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        else
        {
            m.SetFloat("_Mode", 3f); // Standard shader: Transparent
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        }
    }
}
#endif
