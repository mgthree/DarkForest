using System.Collections.Generic;
using Game.EnvironmentRendering;
using Game.Player;
using UnityEditor;
using UnityEngine;

internal static class BlackForestHarvestArt
{
    private const string Art = "Assets/BlackForestPreview/Textures/Harvestable/";

    // Rectangles are in the source Aseprite canvas, with Y measured from the top.
    private static readonly (int id, RectInt vine, RectInt fruit)[] Plants =
    {
        (1365, new RectInt(1368,0,10,248), new RectInt(1346,248,37,75)),
        (1560, new RectInt(1555,455,15,113), new RectInt(1546,568,30,54)),
        (2230, new RectInt(2218,0,20,362), new RectInt(2208,362,45,68)),
        (2675, new RectInt(2683,22,40,475), new RectInt(2653,497,45,62)),
        (3058, new RectInt(3052,85,13,385), new RectInt(3037,470,41,64)),
        (3214, new RectInt(3214,110,11,335), new RectInt(3199,445,32,53)),
        (3348, new RectInt(3322,86,32,424), new RectInt(3325,510,41,72)),
    };

    internal static void ClearStaticPixels(Color32[] pixels, int width, int height)
    {
        foreach (var plant in Plants)
        {
            Clear(plant.vine);
            Clear(plant.fruit);
        }

        void Clear(RectInt rectangle)
        {
            for (int y = rectangle.yMin; y < rectangle.yMax; y++)
                System.Array.Clear(pixels, (height - 1 - y) * width + rectangle.xMin, rectangle.width);
        }
    }

    internal static HangingFruit[] CreatePlants(PlayerController2D player, EnvironmentRoomRenderer room)
    {
        var output = new List<HangingFruit>();
        foreach (var plant in Plants)
        {
            var existing = GameObject.Find("Painted Blue Fruit " + plant.id);
            if (existing != null)
            {
                output.Add(existing.GetComponent<HangingFruit>());
                continue;
            }

            Texture2D vine = Import(Art + plant.id + "Vine.png", false);
            string fruitPath = Art + plant.id + "Fruit.png";
            Import(fruitPath, true);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(fruitPath);

            var root = new GameObject("Painted Blue Fruit " + plant.id);
            float middleX = (plant.vine.xMin + plant.vine.xMax) * .005f;
            root.transform.position = new Vector3(middleX, (720 - plant.vine.yMin) * .01f);
            var fruit = new GameObject("Original fruit").AddComponent<SpriteRenderer>();
            fruit.transform.SetParent(root.transform, false);
            fruit.sprite = sprite;
            var hanging = root.AddComponent<HangingFruit>();
            const int depth = 5;
            hanging.ConfigurePlacement(plant.vine.height * .01f, depth, player.GetComponent<CapsuleCollider2D>(), fruit);
            Vector2 center = new Vector2((plant.fruit.xMin + plant.fruit.xMax) * .005f,
                (1440 - plant.fruit.yMin - plant.fruit.yMax) * .005f);
            Vector2 end = new Vector2(middleX, (720 - plant.vine.yMax) * .01f);
            hanging.BindPaintedBranch(vine, plant.vine.width * .01f, center - end,
                Mathf.Max(plant.fruit.width, plant.fruit.height) * .005f, plant.id == 1560 ? null : room);
            fruit.transform.position = center;
            root.AddComponent<EnvironmentActorDepth>().Configure(room, depth);
            output.Add(hanging);
        }

        return output.ToArray();
    }

    private static Texture2D Import(string path, bool sprite)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.filterMode = FilterMode.Point;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
