using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Moves meshes that are stored inside the scene file (for example after Polybrush painting) into separate .asset files.
// This keeps the scene file small so it can be pushed to GitHub.
public static class SceneMeshExtractor
{
    private const string OutputFolder = "Assets/Meshes/SceneMeshes";
    private const string PolybrushComponentName = "PolybrushMesh";

    [MenuItem("Tools/Sakura Drive/1. Report Scene Meshes")]
    private static void ReportSceneMeshes()
    {
        HashSet<Mesh> meshes = new HashSet<Mesh>();
        MeshFilter[] filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        MeshCollider[] colliders = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MeshFilter filter in filters)
        {
            if (IsSceneMesh(filter.sharedMesh) && meshes.Add(filter.sharedMesh))
            {
                Debug.Log($"[Scene mesh] {GetPath(filter.transform)} | '{filter.sharedMesh.name}' | {filter.sharedMesh.vertexCount} vertices", filter);
            }
        }

        foreach (MeshCollider meshCollider in colliders)
        {
            if (IsSceneMesh(meshCollider.sharedMesh) && meshes.Add(meshCollider.sharedMesh))
            {
                Debug.Log($"[Scene mesh, collider] {GetPath(meshCollider.transform)} | '{meshCollider.sharedMesh.name}' | {meshCollider.sharedMesh.vertexCount} vertices", meshCollider);
            }
        }

        Debug.Log($"[SceneMeshExtractor] Meshes stored inside the scene: {meshes.Count}");
    }

    [MenuItem("Tools/Sakura Drive/2. Extract Scene Meshes To Assets")]
    private static void ExtractSceneMeshes()
    {
        bool confirmed = EditorUtility.DisplayDialog("Extract scene meshes", "Make a backup copy of Game.unity before continuing. Continue?", "Continue", "Cancel");

        if (!confirmed) return;

        Directory.CreateDirectory(OutputFolder);

        Dictionary<Mesh, Mesh> savedMeshes = new Dictionary<Mesh, Mesh>();
        MeshFilter[] filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int removedPolybrush = 0;

        foreach (MeshFilter filter in filters)
        {
            Mesh sceneMesh = filter.sharedMesh;

            if (!IsSceneMesh(sceneMesh)) continue;

            // Snapshot the painted mesh before Polybrush is removed, because removing it can restore the original mesh.
            Mesh savedMesh = GetOrSaveMesh(sceneMesh, filter.name, savedMeshes);

            if (RemovePolybrushComponent(filter.gameObject)) removedPolybrush++;

            filter.sharedMesh = savedMesh;
            EditorUtility.SetDirty(filter);

            MeshCollider sameObjectCollider = filter.GetComponent<MeshCollider>();

            if (sameObjectCollider != null && sameObjectCollider.sharedMesh == sceneMesh)
            {
                sameObjectCollider.sharedMesh = savedMesh;
                EditorUtility.SetDirty(sameObjectCollider);
            }
        }

        MeshCollider[] colliders = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (MeshCollider meshCollider in colliders)
        {
            Mesh sceneMesh = meshCollider.sharedMesh;

            if (!IsSceneMesh(sceneMesh)) continue;

            meshCollider.sharedMesh = GetOrSaveMesh(sceneMesh, meshCollider.name + "_Collider", savedMeshes);
            EditorUtility.SetDirty(meshCollider);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();

        Debug.Log($"[SceneMeshExtractor] Saved {savedMeshes.Count} meshes to {OutputFolder}. Removed {removedPolybrush} Polybrush components. Scene saved.");
    }

    [MenuItem("Tools/Sakura Drive/3. Bake Polybrush Components")]
    private static void BakePolybrushComponents()
    {
        bool confirmed = EditorUtility.DisplayDialog("Bake Polybrush", "Make a backup copy of Game.unity before continuing. Continue?", "Continue", "Cancel");

        if (!confirmed) return;

        Directory.CreateDirectory(OutputFolder);

        MeshRenderer[] renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int baked = 0;
        int skipped = 0;

        foreach (MeshRenderer meshRenderer in renderers)
        {
            Component polybrush = meshRenderer.GetComponent(PolybrushComponentName);

            if (polybrush == null) continue;

            MeshFilter filter = meshRenderer.GetComponent<MeshFilter>();

            if (filter == null || filter.sharedMesh == null || IsLockedByPrefab(polybrush))
            {
                Debug.LogWarning($"[SceneMeshExtractor] Skipped '{GetPath(meshRenderer.transform)}' (no mesh or locked by prefab).", meshRenderer);
                skipped++;
                continue;
            }

            Mesh baseMesh = filter.sharedMesh;
            Mesh streams = meshRenderer.additionalVertexStreams;
            Mesh bakedMesh = Object.Instantiate(baseMesh);
            bakedMesh.name = baseMesh.name + "_Painted";

            // Copy the painted data (colors, UVs, normals) from the Polybrush vertex stream into the new mesh.
            if (streams != null) CopyVertexStreams(streams, bakedMesh, meshRenderer);
            else Debug.LogWarning($"[SceneMeshExtractor] '{GetPath(meshRenderer.transform)}' has no vertex stream. Its painting may be lost.", meshRenderer);

            string path = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/" + MakeSafeFileName(meshRenderer.name) + "_Painted.asset");
            AssetDatabase.CreateAsset(bakedMesh, path);

            Object.DestroyImmediate(polybrush);

            meshRenderer.additionalVertexStreams = null;
            filter.sharedMesh = bakedMesh;
            EditorUtility.SetDirty(meshRenderer);
            EditorUtility.SetDirty(filter);
            baked++;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();

        Debug.Log($"[SceneMeshExtractor] Baked {baked} Polybrush objects to {OutputFolder}. Skipped {skipped}. Scene saved.");
    }

    private static void CopyVertexStreams(Mesh source, Mesh target, Object context)
    {
        int count = target.vertexCount;

        if (source.vertexCount != count)
        {
            Debug.LogWarning($"[SceneMeshExtractor] Vertex count mismatch on '{context.name}'. Painting was not copied.", context);
            return;
        }

        Color[] colors = source.colors;

        if (colors.Length == count) target.colors = colors;

        Vector3[] normals = source.normals;

        if (normals.Length == count) target.normals = normals;

        List<Vector4> uvs = new List<Vector4>();

        for (int channel = 0; channel < 4; channel++)
        {
            uvs.Clear();
            source.GetUVs(channel, uvs);

            if (uvs.Count == count) target.SetUVs(channel, uvs);
        }
    }

    private static bool IsLockedByPrefab(Component component)
    {
        return PrefabUtility.IsPartOfPrefabInstance(component) && !PrefabUtility.IsAddedComponentOverride(component);
    }

    private static Mesh GetOrSaveMesh(Mesh sceneMesh, string objectName, Dictionary<Mesh, Mesh> savedMeshes)
    {
        if (savedMeshes.TryGetValue(sceneMesh, out Mesh existing)) return existing;

        Mesh copy = Object.Instantiate(sceneMesh);
        copy.name = sceneMesh.name;

        string fileName = MakeSafeFileName(objectName) + ".asset";
        string path = AssetDatabase.GenerateUniqueAssetPath(OutputFolder + "/" + fileName);

        AssetDatabase.CreateAsset(copy, path);
        savedMeshes.Add(sceneMesh, copy);

        return copy;
    }

    private static bool RemovePolybrushComponent(GameObject target)
    {
        Component polybrush = target.GetComponent(PolybrushComponentName);

        if (polybrush == null) return false;

        if (IsLockedByPrefab(polybrush))
        {
            Debug.LogWarning($"[SceneMeshExtractor] Polybrush component on '{GetPath(target.transform)}' belongs to a prefab and was not removed.", target);
            return false;
        }

        Object.DestroyImmediate(polybrush);

        return true;
    }

    private static bool IsSceneMesh(Mesh mesh)
    {
        if (mesh == null) return false;

        // A mesh with no asset path lives only inside the scene file.
        return string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh));
    }

    private static string MakeSafeFileName(string name)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');

        return string.IsNullOrWhiteSpace(name) ? "Mesh" : name;
    }

    private static string GetPath(Transform transform)
    {
        string path = transform.name;

        while (transform.parent != null)
        {
            transform = transform.parent;
            path = transform.name + "/" + path;
        }

        return path;
    }
}
