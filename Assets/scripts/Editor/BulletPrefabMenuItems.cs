using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Creates a ready-to-use enemy bullet prefab (trigger sphere, kinematic body, HitBox layer).</summary>
public static class BulletPrefabMenuItems
{
    const string Folder = "Assets/prefab/characters/enemies/bullets";
    const string PrefabPath = Folder + "/EnemyBullet.prefab";

    [MenuItem("Tools/THPerfection/Create Enemy Bullet Prefab")]
    static void CreateEnemyBulletPrefab()
    {
        if (File.Exists(PrefabPath)
            && !EditorUtility.DisplayDialog("Enemy bullet", $"{PrefabPath} exists. Overwrite?", "Overwrite", "Cancel"))
            return;

        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        try
        {
            go.name = "EnemyBullet";
            go.layer = CombatLayers.HitBoxLayer;
            go.transform.localScale = Vector3.one * 0.3f;

            var sphere = go.GetComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.includeLayers = CombatLayers.HitBoxIncludeMask;

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            go.AddComponent<BulletAuthoring>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"Created {PrefabPath}. Drag it into BulletPatternAuthoring.BulletPrefab on an enemy.");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
