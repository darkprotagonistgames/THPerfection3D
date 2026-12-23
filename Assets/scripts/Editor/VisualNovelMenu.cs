using System;
using System.Collections.Generic;
using System.IO;
using THPerfection.Progress;
using THPerfection.VisualNovel;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor helpers for visual novel scenes: sample content, playing a selected scene, and forgetting
/// player progress for testing. Existing assets are left as they are when samples are created again.
/// </summary>
public static class VisualNovelMenu
{
    const string Root = "Assets/VisualNovel";
    const string SceneFolder = Root + "/Scenes";
    const string ImageFolder = Root + "/Images";
    const string CatalogPath = Root + "/Resources/" + VisualNovelCatalog.ResourceName + ".asset";

    const int ImageWidth = 1200;
    const int ImageHeight = 540;

    static readonly Color32 NeutralBg1 = new(0x1E, 0x1F, 0x1B, 0xFF);
    static readonly Color32 NeutralBg3 = new(0x57, 0x55, 0x48, 0xFF);
    static readonly Color32 LuBg3 = new(0x5A, 0x34, 0x30, 0xFF);
    static readonly Color32 LuFg1 = new(0xD4, 0x6A, 0x3A, 0xFF);
    static readonly Color32 LuFg2 = new(0xF0, 0xC0, 0x6A, 0xFF);

    [MenuItem("THPerfection/Visual Novel/Play Selected Scene")]
    static void PlaySelected()
    {
        if (!VisualNovelDirector.Preview(Selection.activeObject as VisualNovelScene))
            Debug.LogWarning("[VisualNovel] The scene could not play. It may already be playing, have no pages, or there is no HUD.");
    }

    [MenuItem("THPerfection/Visual Novel/Play Selected Scene", true)]
    static bool CanPlaySelected() => Application.isPlaying && Selection.activeObject is VisualNovelScene;

    [MenuItem("THPerfection/Visual Novel/Reset Player Progress")]
    static void ResetProgress()
    {
        PlayerProgress.Current.Reset();
        Debug.Log("[PlayerProgress] Forgot all finished scenes and seen enemies.");
    }

    [MenuItem("THPerfection/Visual Novel/Show Progress File")]
    static void ShowProgressFile()
    {
        if (File.Exists(FileProgressStorage.DefaultPath))
            EditorUtility.RevealInFinder(FileProgressStorage.DefaultPath);
        else
            Debug.Log($"[PlayerProgress] No progress saved yet. It will be at {FileProgressStorage.DefaultPath}.");
    }

    [MenuItem("THPerfection/Visual Novel/Create Sample Scenes")]
    public static void CreateSamples()
    {
        EnsureFolder("Assets", "VisualNovel");
        EnsureFolder(Root, "Scenes");
        EnsureFolder(Root, "Images");
        EnsureFolder(Root, "Resources");

        Sprite fallen = Image("PlaceholderDeath", new RectInt(330, 90, 480, 90), new RectInt(840, 90, 100, 100));
        Sprite far = Image("PlaceholderZombiFar", new RectInt(560, 90, 80, 150), new RectInt(575, 250, 50, 50));
        Sprite near = Image("PlaceholderZombiNear", new RectInt(480, 90, 240, 270), new RectInt(535, 380, 130, 120));
        Sprite room = Image("PlaceholderRoom", new RectInt(550, 90, 100, 400), new RectInt(400, 240, 400, 100));

        VisualNovelScene death = SceneAsset("PlayerDeath", "player_death",
            Page(null, "Placeholder death scene.\n\nReplace this text and image in Assets/VisualNovel/Scenes.", fallen));
        VisualNovelScene zombi = SceneAsset("FirstZombi", "first_zombi",
            Page("???", "Placeholder first-enemy scene. This page plays two images in a row.", far, near),
            Page("Lu", "This page has no image of its own, so the last one stays."));
        VisualNovelScene bigX = SceneAsset("BigXRoom", "room_bigx",
            Page(null, "Placeholder room scene. It plays the first time you enter a bigX room in a run.", room));

        if (AssetDatabase.LoadAssetAtPath<VisualNovelCatalog>(CatalogPath) == null)
        {
            var catalog = ScriptableObject.CreateInstance<VisualNovelCatalog>();
            catalog.Entries.Add(Entry(VisualNovelTrigger.PlayerDeath, string.Empty, death, VisualNovelRepeat.EveryTime));
            catalog.Entries.Add(Entry(VisualNovelTrigger.EnemySeen, "zombi", zombi, VisualNovelRepeat.OnceEver));
            catalog.Entries.Add(Entry(VisualNovelTrigger.RoomEntered, "bigX", bigX, VisualNovelRepeat.OncePerRun));
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[VisualNovel] Sample scenes in {SceneFolder}, catalog at {CatalogPath}.");
    }

    static VisualNovelCatalog.Entry Entry(VisualNovelTrigger trigger, string name, VisualNovelScene scene, VisualNovelRepeat repeat) =>
        new() { Trigger = trigger, Name = name, Scene = scene, Repeat = repeat };

    static VisualNovelScene.Page Page(string speaker, string text, params Sprite[] images) =>
        new() { Speaker = speaker, Text = text, Images = new List<Sprite>(images) };

    static VisualNovelScene SceneAsset(string assetName, string id, params VisualNovelScene.Page[] pages)
    {
        string path = $"{SceneFolder}/{assetName}.asset";
        var scene = AssetDatabase.LoadAssetAtPath<VisualNovelScene>(path);
        if (scene != null)
            return scene;

        scene = ScriptableObject.CreateInstance<VisualNovelScene>();
        scene.SceneId = id;
        scene.Pages.AddRange(pages);
        AssetDatabase.CreateAsset(scene, path);
        return scene;
    }

    /// <summary>Flat placeholder picture: a floor, a body and a head, in palette colors only.</summary>
    static Sprite Image(string imageName, RectInt body, RectInt head)
    {
        string path = $"{ImageFolder}/{imageName}.png";
        if (!File.Exists(path))
        {
            var pixels = new Color32[ImageWidth * ImageHeight];
            Array.Fill(pixels, NeutralBg1);
            Fill(pixels, new RectInt(0, 0, ImageWidth, 90), LuBg3);
            Fill(pixels, new RectInt(0, 86, ImageWidth, 4), NeutralBg3);
            Fill(pixels, body, LuFg1);
            Fill(pixels, head, LuFg2);

            var texture = new Texture2D(ImageWidth, ImageHeight, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void Fill(Color32[] pixels, RectInt rect, Color32 color)
    {
        for (int y = rect.yMin; y < rect.yMax; y++)
            Array.Fill(pixels, color, y * ImageWidth + rect.xMin, rect.width);
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }
}
