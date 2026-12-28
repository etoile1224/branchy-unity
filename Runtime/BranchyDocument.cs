// Branchy Studio — Engine JSON v1 data model.
// Mirrors shared/engine-schema.ts in the Branchy repo (docs/ENGINE_JSON_V1.md).
// Unknown fields are ignored (forward-compatible); `SchemaVersion` is checked
// by BranchyScript.Parse so a v2 document fails loudly instead of silently.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BranchyStudio
{
    [Serializable]
    public sealed class BranchyDocument
    {
        public const int SupportedSchemaVersion = 1;

        [JsonProperty("schemaVersion")] public int SchemaVersion;
        [JsonProperty("generator")] public string Generator;
        [JsonProperty("exportedAt")] public string ExportedAt;
        [JsonProperty("project")] public BranchyProjectInfo Project = new BranchyProjectInfo();
        [JsonProperty("variables")] public List<BranchyVariableDef> Variables = new List<BranchyVariableDef>();
        [JsonProperty("sheets")] public List<BranchySheet> Sheets = new List<BranchySheet>();

        /// <summary>
        /// Find a node by id. Returns null when absent. Two sheets may use the same id:
        /// with <paramref name="from"/>, that sheet is read first and the others only
        /// when it does not have the id — what the Branchy app does. Without it, the
        /// first sheet that has the id.
        /// </summary>
        public BranchyNode FindNode(string id, out BranchySheet sheet, BranchySheet from = null)
        {
            if (from != null)
            {
                foreach (var n in from.Nodes)
                {
                    if (n.Id == id) { sheet = from; return n; }
                }
            }
            foreach (var s in Sheets)
            {
                if (ReferenceEquals(s, from)) continue;
                foreach (var n in s.Nodes)
                {
                    if (n.Id == id) { sheet = s; return n; }
                }
            }
            sheet = null;
            return null;
        }

        /// <summary>
        /// Resolve a `next` entry: node id, sheet name (→ its first node), or null for END/unknown.
        /// <paramref name="from"/> is the sheet the entry is written in (see <see cref="FindNode"/>).
        /// </summary>
        public BranchyNode ResolveNext(string target, out BranchySheet sheet, BranchySheet from = null)
        {
            sheet = null;
            if (string.IsNullOrEmpty(target) || target == "END") return null;
            var node = FindNode(target, out sheet, from);
            if (node != null) return node;
            foreach (var s in Sheets)
            {
                if (s.Name == target && s.Nodes.Count > 0) { sheet = s; return s.Nodes[0]; }
            }
            return null;
        }
    }

    [Serializable]
    public sealed class BranchyProjectInfo
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("locales")] public List<string> Locales = new List<string>();
    }

    [Serializable]
    public sealed class BranchyVariableDef
    {
        [JsonProperty("name")] public string Name;
        /// <summary>"number" | "boolean" | "string"</summary>
        [JsonProperty("type")] public string Type = "number";
        /// <summary>Raw initial value (double / bool / string). Use <see cref="InitialValue"/>.</summary>
        [JsonProperty("initial")] public JToken Initial;
        [JsonProperty("description")] public string Description;

        public object InitialValue
        {
            get
            {
                if (Initial == null || Initial.Type == JTokenType.Null)
                {
                    switch (Type) { case "boolean": return false; case "string": return ""; default: return 0d; }
                }
                switch (Initial.Type)
                {
                    case JTokenType.Boolean: return Initial.Value<bool>();
                    case JTokenType.Integer:
                    case JTokenType.Float: return Initial.Value<double>();
                    default: return Initial.ToString();
                }
            }
        }
    }

    [Serializable]
    public sealed class BranchySheet
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("nodes")] public List<BranchyNode> Nodes = new List<BranchyNode>();
    }

    [Serializable]
    public sealed class BranchyNode
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("type")] public string Type;
        [JsonProperty("character")] public string Character;
        [JsonProperty("text")] public string Text;
        [JsonProperty("label")] public string Label;
        [JsonProperty("prompt")] public string Prompt;
        [JsonProperty("inputSlot")] public int? InputSlot;
        [JsonProperty("inputVariable")] public string InputVariable;
        [JsonProperty("choices")] public List<BranchyChoice> Choices;
        [JsonProperty("conditions")] public List<BranchyConditionBranch> Conditions;
        [JsonProperty("effects")] public List<BranchyEffect> Effects;
        [JsonProperty("next")] public List<string> Next;
        [JsonProperty("dependents")] public List<BranchyDependent> Dependents;
        [JsonProperty("translations")] public Dictionary<string, string> Translations;

        public bool HasChoices => Choices != null && Choices.Count > 0;
        public bool HasConditions => Conditions != null && Conditions.Count > 0;
        public bool IsUserInput => InputSlot.HasValue;

        public string TextFor(string locale)
        {
            if (!string.IsNullOrEmpty(locale) && Translations != null && Translations.TryGetValue(locale, out var t) && !string.IsNullOrEmpty(t)) return t;
            return Text ?? Prompt ?? Label ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class BranchyChoice
    {
        [JsonProperty("text")] public string Text;
        [JsonProperty("next")] public List<string> Next = new List<string>();
        [JsonProperty("effects")] public List<BranchyEffect> Effects;
        [JsonProperty("translations")] public Dictionary<string, string> Translations;

        public string TextFor(string locale)
        {
            if (!string.IsNullOrEmpty(locale) && Translations != null && Translations.TryGetValue(locale, out var t) && !string.IsNullOrEmpty(t)) return t;
            return Text ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class BranchyConditionBranch
    {
        /// <summary>"AND" | "OR" | "ELSE" (null → AND)</summary>
        [JsonProperty("logic")] public string Logic;
        [JsonProperty("conditions")] public List<BranchyCondition> Conditions = new List<BranchyCondition>();
        [JsonProperty("raw")] public string Raw;
        [JsonProperty("next")] public List<string> Next = new List<string>();
    }

    [Serializable]
    public sealed class BranchyCondition
    {
        [JsonProperty("variable")] public string Variable;
        /// <summary>">=" | "<=" | ">" | "<" | "==" | "!="</summary>
        [JsonProperty("operator")] public string Operator;
        [JsonProperty("value")] public JToken Value;
    }

    /// <summary>`{variable, operator, value}` or `{raw}` (parse failure in Branchy — ignored with a warning).</summary>
    [Serializable]
    public sealed class BranchyEffect
    {
        [JsonProperty("variable")] public string Variable;
        /// <summary>"+=" | "-=" | "="</summary>
        [JsonProperty("operator")] public string Operator;
        [JsonProperty("value")] public double Value;
        [JsonProperty("raw")] public string Raw;
        public bool IsRaw => !string.IsNullOrEmpty(Raw);
    }

    [Serializable]
    public sealed class BranchyDependent
    {
        [JsonProperty("character")] public string Character;
        [JsonProperty("text")] public string Text;
        [JsonProperty("type")] public string Type;
        [JsonProperty("effects")] public List<BranchyEffect> Effects;
        [JsonProperty("translations")] public Dictionary<string, string> Translations;

        public string TextFor(string locale)
        {
            if (!string.IsNullOrEmpty(locale) && Translations != null && Translations.TryGetValue(locale, out var t) && !string.IsNullOrEmpty(t)) return t;
            return Text ?? string.Empty;
        }
    }
}
