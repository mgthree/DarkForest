using System;
using System.Collections.Generic;
using System.IO;
using Game.EnvironmentRendering;
using Game.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;


public static class BlackForestPreviewBuilder
{
    private const string Folder = "Assets/BlackForestPreview";
    private const string ScenePath = Folder + "/BlackForestPreview.unity";
    private const float Cell = .04f;

    [MenuItem("Tools/黑森林/打开或生成预览并运行")]
    private static void BuildAndPlay()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(ScenePath))
            EditorSceneManager.OpenScene(ScenePath);
        else
            Build();
        EditorApplication.isPlaying = true;
    }

    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var art = new GameObject("Black Forest - original visual layer order");
        string[] names = { "Layer 1", "Layer 6", "Layer 10", "Layer 9", "Layer 7", "Layer 3", "Layer 4", "Layer 5", "Layer 8" };
        var unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (!unlit) throw new InvalidOperationException("Missing URP 2D Sprite-Unlit shader");
        string materialPath = Folder + "/PreviewSprites.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            material = new Material(unlit);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        for (int index = 0; index < names.Length; index++)
        {
            string path = Folder + "/Textures/" + names[index] + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            var spriteSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(spriteSettings);
            spriteSettings.spriteMeshType = SpriteMeshType.FullRect;
            spriteSettings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(spriteSettings);
            importer.maxTextureSize = 4096;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!sprite || sprite.rect.width != 3840 || sprite.rect.height != 720)
                throw new InvalidOperationException("Unexpected sprite dimensions: " + names[index]);
            var renderer = new GameObject(names[index]).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(art.transform);
            renderer.transform.localPosition = new Vector3(19.2f, 3.6f);
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = index * 10;
        }

        var composite = BuildGeometry();
        Physics2D.SyncTransforms();
        AssertSolid(new Vector2(4.25f, 1.43f), true, "left floating platform");
        AssertSolid(new Vector2(4.25f, 1.0f), false, "space below left platform");
        AssertSolid(new Vector2(15.5f, 2.8f), true, "central roof");
        AssertSolid(new Vector2(15.5f, 1.5f), false, "central opening");
        AssertSolid(new Vector2(30, .07f), true, "right ground");
        AssertSolid(new Vector2(30, .25f), false, "air above right ground");

        var player = new GameObject("Preview player", typeof(PlayerController2D));
        player.transform.position = new Vector3(3.7f, 1.35f);
        var body = player.GetComponent<Rigidbody2D>();
        body.freezeRotation = true;
        body.gravityScale = 2;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var capsule = player.GetComponent<CapsuleCollider2D>();
        capsule.size = new Vector2(.32f, .62f);
        var controller = new SerializedObject(player.GetComponent<PlayerController2D>());
        controller.FindProperty("groundLayers").intValue = 1;
        controller.FindProperty("maxSpeed").floatValue = 4.5f;
        controller.FindProperty("jumpSpeed").floatValue = 7.2f;
        controller.ApplyModifiedPropertiesWithoutUndo();

        var marker = new GameObject("Player preview marker").AddComponent<SpriteRenderer>();
        marker.transform.SetParent(player.transform, false);

        marker.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        if (marker.sprite)
        {
            Vector3 spriteSize = marker.sprite.bounds.size;
            marker.transform.localScale = new Vector3(.32f / spriteSize.x, .62f / spriteSize.y, 1);
        }
        marker.sharedMaterial = material;
        marker.color = new Color(.8f, .88f, .66f);
        marker.sortingOrder = 65;

        var camera = new GameObject("Black Forest Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.orthographic = true;
        camera.orthographicSize = 3.6f;
        camera.backgroundColor = Color.black;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.transform.position = new Vector3(6.4f, 3.6f, -10f);
        var cameraControls = new SerializedObject(camera.gameObject.AddComponent<EnvironmentTestCamera>());
        cameraControls.FindProperty("cameraToMove").objectReferenceValue = camera;
        cameraControls.FindProperty("playerToFollow").objectReferenceValue = player.transform;
        cameraControls.FindProperty("playerCamera").boolValue = true;
        cameraControls.ApplyModifiedPropertiesWithoutUndo();

        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save preview scene");
        AssetDatabase.SaveAssets();
        Debug.Log("BLACK_FOREST_OK collision paths=" + composite.pathCount);
    }

    public static CompositeCollider2D BuildGeometry()
    {
        byte[] mask = File.ReadAllBytes(Folder + "/Textures/Collision.bytes");
        if (mask.Length != 960 * 180) throw new InvalidDataException("Invalid Layer 3 mask size");
        var geometry = new GameObject("Layer 3 - collision grid", typeof(Rigidbody2D), typeof(CompositeCollider2D));
        geometry.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        var composite = geometry.GetComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Manual;
        composite.vertexDistance = .005f;
        var active = new Dictionary<Vector2Int, BoxCollider2D>();
        for (int y = 0; y < 180; y++)
        {
            var next = new Dictionary<Vector2Int, BoxCollider2D>();
            for (int x = 0; x < 960;)
            {
                if (mask[y * 960 + x] == 0) { x++; continue; }
                int start = x++;
                while (x < 960 && mask[y * 960 + x] != 0) x++;
                var run = new Vector2Int(start, x);
                if (!active.TryGetValue(run, out var box))
                {
                    box = geometry.AddComponent<BoxCollider2D>();
                    box.size = new Vector2((x - start) * Cell, Cell);
                    box.offset = new Vector2((start + x) * Cell / 2, (y + .5f) * Cell);
                    box.usedByComposite = true;
                }
                else
                {
                    box.size += new Vector2(0, Cell);
                    box.offset += new Vector2(0, Cell / 2);
                }
                next.Add(run, box);
            }
            active = next;
        }
        composite.GenerateGeometry();
        return composite;
    }

    private static void AssertSolid(Vector2 point, bool expected, string label)
    {
        if ((Physics2D.OverlapPoint(point) != null) != expected)
            throw new InvalidOperationException("Collision probe failed: " + label + " at " + point);
    }

}
