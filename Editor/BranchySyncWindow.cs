// Branchy Studio — Sync window (Window ▸ Branchy ▸ Sync).
//
// Pulls an Engine JSON v1 document from the Branchy Export API with a
// personal API token (Settings ▸ API tokens in Branchy) and writes it to a
// `.branchy` asset. Sends `If-None-Match` with the last ETag so unchanged
// projects cost a 304 and no re-import.
//
// Token storage: EditorPrefs (per machine/user), never in the project.

using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace BranchyStudio.Editor
{
    public sealed class BranchySyncWindow : EditorWindow
    {
        private const string PrefServer = "BranchyStudio.Sync.Server";
        private const string PrefToken = "BranchyStudio.Sync.Token";
        private const string PrefProject = "BranchyStudio.Sync.Project";
        private const string PrefPath = "BranchyStudio.Sync.Path";
        private const string PrefLocales = "BranchyStudio.Sync.Locales";
        private const string PrefEtagPrefix = "BranchyStudio.Sync.Etag.";

        private string _server = "https://api.branchystudio.com";
        private string _token = "";
        private string _projectId = "";
        private string _assetPath = "Assets/Branchy/script.branchy";
        private string _locales = "";
        private string _status = "";
        private bool _busy;
        private UnityWebRequest _request;

        [MenuItem("Window/Branchy/Sync")]
        public static void Open() => GetWindow<BranchySyncWindow>("Branchy Sync");

        private void OnEnable()
        {
            _server = EditorPrefs.GetString(PrefServer, _server);
            _token = EditorPrefs.GetString(PrefToken, _token);
            _projectId = EditorPrefs.GetString(PrefProject, _projectId);
            _assetPath = EditorPrefs.GetString(PrefPath, _assetPath);
            _locales = EditorPrefs.GetString(PrefLocales, _locales);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Branchy Studio → Unity", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Create a token in Branchy: Settings ▸ API tokens (scope export:read). The token is stored in EditorPrefs on this machine only.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            _server = EditorGUILayout.TextField("Server", _server);
            _token = EditorGUILayout.PasswordField("API token", _token);
            _projectId = EditorGUILayout.TextField("Project id", _projectId);
            _assetPath = EditorGUILayout.TextField("Asset path (.branchy)", _assetPath);
            _locales = EditorGUILayout.TextField("Locales (optional, ko,en)", _locales);
            if (EditorGUI.EndChangeCheck())
            {
                EditorPrefs.SetString(PrefServer, _server);
                EditorPrefs.SetString(PrefToken, _token);
                EditorPrefs.SetString(PrefProject, _projectId);
                EditorPrefs.SetString(PrefPath, _assetPath);
                EditorPrefs.SetString(PrefLocales, _locales);
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(_busy || string.IsNullOrWhiteSpace(_token) || string.IsNullOrWhiteSpace(_projectId)))
            {
                if (GUILayout.Button(_busy ? "Syncing…" : "Sync now")) Sync(force: false);
                if (GUILayout.Button("Force re-download (ignore ETag)")) Sync(force: true);
            }
            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        private string EtagKey => PrefEtagPrefix + _projectId + "|" + _assetPath;

        private void Sync(bool force)
        {
            var url = $"{_server.TrimEnd('/')}/api/export/projects/{Uri.EscapeDataString(_projectId.Trim())}/engine.json";
            if (!string.IsNullOrWhiteSpace(_locales)) url += "?locales=" + Uri.EscapeDataString(_locales.Replace(" ", ""));

            _request = UnityWebRequest.Get(url);
            _request.SetRequestHeader("Authorization", "Bearer " + _token.Trim());
            _request.SetRequestHeader("Accept", "application/json");
            var etag = force ? "" : EditorPrefs.GetString(EtagKey, "");
            if (!string.IsNullOrEmpty(etag)) _request.SetRequestHeader("If-None-Match", etag);

            _busy = true;
            _status = "Requesting " + url;
            var op = _request.SendWebRequest();
            op.completed += _ => OnCompleted();
        }

        private void OnCompleted()
        {
            _busy = false;
            try
            {
                var code = _request.responseCode;
                if (code == 304)
                {
                    _status = "Up to date (304 Not Modified).";
                    return;
                }
                if (_request.result != UnityWebRequest.Result.Success || code != 200)
                {
                    _status = $"Failed: HTTP {code} {_request.error}\n{_request.downloadHandler?.text}";
                    return;
                }
                var text = _request.downloadHandler.text;
                BranchyScript.Parse(text); // schema check before touching the asset
                var dir = Path.GetDirectoryName(_assetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_assetPath, text);
                AssetDatabase.ImportAsset(_assetPath, ImportAssetOptions.ForceUpdate);
                var newEtag = _request.GetResponseHeader("ETag") ?? "";
                EditorPrefs.SetString(EtagKey, newEtag);
                var asset = AssetDatabase.LoadAssetAtPath<BranchyScript>(_assetPath);
                if (asset != null) { asset.SetJson(text, newEtag); EditorUtility.SetDirty(asset); }
                _status = $"Synced → {_assetPath}\nETag {newEtag}";
                Selection.activeObject = asset;
            }
            catch (Exception ex)
            {
                _status = "Failed: " + ex.Message;
            }
            finally
            {
                _request.Dispose();
                _request = null;
                Repaint();
            }
        }
    }
}
