using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EnvironmentRendering.Editor
{
    internal sealed class EnvironmentArtReimport : AssetPostprocessor
    {
        private static readonly HashSet<string> Pending = new HashSet<string>();

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (string path in imported)
            {
                if (path.EndsWith(".aseprite", StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.LoadAssetAtPath<EnvironmentArt>(Path.ChangeExtension(path, ".EnvironmentArt.asset")) != null)
                    Pending.Add(path);
            }
            if (Pending.Count == 0) return;
            EditorApplication.delayCall -= ImportPending;
            EditorApplication.delayCall += ImportPending;
        }

        private static void ImportPending()
        {
            var sources = new List<string>(Pending);
            Pending.Clear();
            foreach (string path in sources)
            {
                try { EnvironmentArtImport.Import(path); }
                catch (Exception error) { Debug.LogError("V0.3 素材导入失败 " + path + "\n" + error.Message); }
            }
        }
    }
}
