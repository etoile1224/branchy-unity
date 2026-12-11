// Branchy Studio — ScriptableObject wrapper around an Engine JSON v1 document.
// Created by BranchyScriptImporter (`.branchy` files) or by the Sync window.
// The raw JSON is kept as the serialized source of truth; the parsed
// document is a lazily-built cache so asset serialization stays trivial.

using System;
using Newtonsoft.Json;
using UnityEngine;

namespace BranchyStudio
{
    public sealed class BranchyScript : ScriptableObject
    {
        [SerializeField, TextArea(3, 10)] private string json = "";
        [SerializeField] private string sourceEtag = "";
        [SerializeField] private string importedAt = "";

        [NonSerialized] private BranchyDocument _document;
        [NonSerialized] private string _parsedFrom;

        public string Json => json;
        public string SourceEtag => sourceEtag;
        public string ImportedAt => importedAt;

        public BranchyDocument Document
        {
            get
            {
                if (_document == null || !ReferenceEquals(_parsedFrom, json))
                {
                    _document = Parse(json);
                    _parsedFrom = json;
                }
                return _document;
            }
        }

        public void SetJson(string newJson, string etag = null)
        {
            json = newJson ?? "";
            sourceEtag = etag ?? "";
            importedAt = DateTime.UtcNow.ToString("o");
            _document = null;
            _parsedFrom = null;
        }

        /// <summary>Parse + validate the schema version. Throws on a v≠1 document or malformed JSON.</summary>
        public static BranchyDocument Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new BranchyDocument();
            var doc = JsonConvert.DeserializeObject<BranchyDocument>(text);
            if (doc == null) throw new InvalidOperationException("Branchy: document is empty");
            if (doc.SchemaVersion != BranchyDocument.SupportedSchemaVersion)
            {
                throw new InvalidOperationException(
                    $"Branchy: unsupported schemaVersion {doc.SchemaVersion} (this importer reads v{BranchyDocument.SupportedSchemaVersion})");
            }
            return doc;
        }
    }
}
