#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

// Editor tool: takes a top-down picture of the island and saves it as the minimap texture.
// It also writes the island corners into HUDController, so the car arrow lands in the right place.
// Open it from the top menu: Tools > Sakura Drive > Minimap Baker.
// This file must be inside a folder named "Editor" (for example Assets/Editor/MinimapBaker.cs).
public class MinimapBaker : EditorWindow
{
    private const string SavePath = "Assets/UI/Textures/UI_Minimap_Island.png";

    private Vector2 _center = Vector2.zero;
    private float _size = 1000f;
    private float _cameraHeight = 500f;
    private int _resolution = 2048;
    private LayerMask _layers = ~0;
    private Color _backgroundColor = new Color(0.16f, 0.19f, 0.27f, 1f);
    private int _warmupRenders = 4;

    [MenuItem("Tools/Sakura Drive/Minimap Baker")]
    private static void Open()
    {
        GetWindow<MinimapBaker>("Minimap Baker");
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("1. Put the center and the size so the whole island fits.\n2. Press 'Show area' to see the square in the Scene view.\n3. Press 'Bake'.", MessageType.Info);

        _center = EditorGUILayout.Vector2Field("Center (world X, Z)", _center);
        _size = EditorGUILayout.FloatField("Size (meters)", _size);
        _cameraHeight = EditorGUILayout.FloatField("Camera height", _cameraHeight);
        _resolution = EditorGUILayout.IntPopup("Resolution", _resolution, new[] { "1024", "2048", "4096" }, new[] { 1024, 2048, 4096 });
        _layers = LayerMaskField("Layers", _layers);
        _backgroundColor = EditorGUILayout.ColorField("Water / empty color", _backgroundColor);

        EditorGUILayout.Space();

        if (GUILayout.Button("Fit to selected objects")) FitToSelection();
        if (GUILayout.Button("Show area")) SceneView.RepaintAll();
        if (GUILayout.Button("Bake", GUILayout.Height(32))) Bake();
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += DrawArea;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DrawArea;
    }

    // Draws the bake square in the Scene view.
    private void DrawArea(SceneView view)
    {
        float half = _size * 0.5f;
        Vector3 a = new Vector3(_center.x - half, 0f, _center.y - half);
        Vector3 b = new Vector3(_center.x + half, 0f, _center.y - half);
        Vector3 c = new Vector3(_center.x + half, 0f, _center.y + half);
        Vector3 d = new Vector3(_center.x - half, 0f, _center.y + half);

        Handles.color = new Color(1f, 0.5f, 0.7f, 1f);
        Handles.DrawPolyLine(a, b, c, d, a);
    }

    // Select the terrain (or the whole island) and press the button to fit the square around it.
    private void FitToSelection()
    {
        if (Selection.gameObjects.Length == 0)
        {
            Debug.LogWarning("MinimapBaker: select the island objects first.");
            return;
        }

        Bounds bounds = new Bounds(Selection.gameObjects[0].transform.position, Vector3.zero);

        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            foreach (Terrain t in go.GetComponentsInChildren<Terrain>()) bounds.Encapsulate(new Bounds(t.transform.position + t.terrainData.size * 0.5f, t.terrainData.size));
        }

        _center = new Vector2(bounds.center.x, bounds.center.z);
        _size = Mathf.Ceil(Mathf.Max(bounds.size.x, bounds.size.z) * 1.05f);
        _cameraHeight = bounds.max.y + 100f;

        SceneView.RepaintAll();
    }

    private void Bake()
    {
        GameObject cameraObject = new GameObject("MinimapBakeCamera");
        cameraObject.hideFlags = HideFlags.HideAndDontSave;

        Camera bakeCamera = cameraObject.AddComponent<Camera>();
        bakeCamera.orthographic = true;
        bakeCamera.orthographicSize = _size * 0.5f;
        bakeCamera.nearClipPlane = 0.3f;
        bakeCamera.farClipPlane = _cameraHeight + 1000f;
        bakeCamera.cullingMask = _layers;
        bakeCamera.clearFlags = CameraClearFlags.SolidColor;
        bakeCamera.backgroundColor = _backgroundColor;

        // Looking straight down: the top of the picture is world +Z (north), the right side is world +X.
        cameraObject.transform.position = new Vector3(_center.x, _cameraHeight, _center.y);
        cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

        RenderTexture renderTexture = new RenderTexture(_resolution, _resolution, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        renderTexture.antiAliasing = 4;
        bakeCamera.targetTexture = renderTexture;

        // HDRP needs a few frames to settle the exposure, otherwise the first picture can be black.
        for (int i = 0; i < _warmupRenders; i++) bakeCamera.Render();

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = renderTexture;

        Texture2D picture = new Texture2D(_resolution, _resolution, TextureFormat.RGBA32, false);
        picture.ReadPixels(new Rect(0, 0, _resolution, _resolution), 0, 0);
        picture.Apply();

        RenderTexture.active = previous;
        bakeCamera.targetTexture = null;

        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        File.WriteAllBytes(SavePath, picture.EncodeToPNG());

        DestroyImmediate(picture);
        DestroyImmediate(renderTexture);
        DestroyImmediate(cameraObject);

        AssetDatabase.ImportAsset(SavePath);
        SetupImporter();
        WriteBoundsToHud();

        Debug.Log($"MinimapBaker: saved {SavePath}");
    }

    private static void SetupImporter()
    {
        TextureImporter importer = AssetImporter.GetAtPath(SavePath) as TextureImporter;
        if (importer == null) return;

        importer.textureType = TextureImporterType.Sprite;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();
    }

    // Writes the island corners into every HUDController in the open scene.
    private void WriteBoundsToHud()
    {
        float half = _size * 0.5f;
        Vector2 min = new Vector2(_center.x - half, _center.y - half);
        Vector2 max = new Vector2(_center.x + half, _center.y + half);

        HUDController[] huds = FindObjectsByType<HUDController>(FindObjectsSortMode.None);

        foreach (HUDController hud in huds)
        {
            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("_worldMin").vector2Value = min;
            so.FindProperty("_worldMax").vector2Value = max;
            so.ApplyModifiedProperties();
        }

        Debug.Log($"MinimapBaker: World Min = {min}, World Max = {max}. Written into {huds.Length} HUDController(s).");
    }

    private static LayerMask LayerMaskField(string label, LayerMask mask)
    {
        string[] names = UnityEditorInternal.InternalEditorUtility.layers;
        int fieldMask = 0;

        for (int i = 0; i < names.Length; i++)
        {
            if ((mask.value & (1 << LayerMask.NameToLayer(names[i]))) != 0) fieldMask |= 1 << i;
        }

        fieldMask = EditorGUILayout.MaskField(label, fieldMask, names);

        int result = 0;

        for (int i = 0; i < names.Length; i++)
        {
            if ((fieldMask & (1 << i)) != 0) result |= 1 << LayerMask.NameToLayer(names[i]);
        }

        mask.value = result;
        return mask;
    }
}
#endif