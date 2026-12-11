// Branchy Studio — ScriptedImporter for `.branchy` files (Engine JSON v1).
// Drop `script.branchy` (the JSON body returned by the Export API) into
// Assets/ and it becomes a BranchyScript asset. Re-importing on file change
// is automatic. Schema-version mismatches surface as import errors.

using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace BranchyStudio.Editor
{
    [ScriptedImporter(1, "branchy")]
    public sealed class BranchyScriptImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var text = File.ReadAllText(ctx.assetPath);
            var asset = ScriptableObject.CreateInstance<BranchyScript>();
            asset.SetJson(text);
            try
            {
                var doc = asset.Document; // forces parse + schema check
                ctx.AddObjectToAsset("script", asset);
                ctx.SetMainObject(asset);
                Debug.Log($"Branchy: imported \"{doc.Project?.Name}\" — {doc.Sheets.Count} sheet(s), {doc.Variables.Count} variable(s)");
            }
            catch (Exception ex)
            {
                ctx.LogImportError($"Branchy import failed: {ex.Message}", asset);
            }
        }
    }

    public static class BranchyMenu
    {
        /// <summary>Assets ▸ Branchy ▸ Import Engine JSON… — copies a `.json` export into a `.branchy` asset.</summary>
        [MenuItem("Assets/Branchy/Import Engine JSON…")]
        public static void ImportEngineJson()
        {
            var src = EditorUtility.OpenFilePanel("Select Branchy Engine JSON", "", "json");
            if (string.IsNullOrEmpty(src)) return;
            var text = File.ReadAllText(src);
            try { BranchyScript.Parse(text); }
            catch (Exception ex) { EditorUtility.DisplayDialog("Branchy", ex.Message, "OK"); return; }

            var folder = "Assets";
            if (Selection.activeObject != null)
            {
                var sel = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (!string.IsNullOrEmpty(sel)) folder = Directory.Exists(sel) ? sel : Path.GetDirectoryName(sel);
            }
            var dest = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(folder, Path.GetFileNameWithoutExtension(src) + ".branchy"));
            File.WriteAllText(dest, text);
            AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceUpdate);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<BranchyScript>(dest);
        }
    }
}
