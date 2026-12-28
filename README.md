# Branchy Studio Importer for Unity

Reads **Engine JSON v1** exported by [Branchy Studio](https://branchystudio.com) (spec: [`Documentation~/ENGINE_JSON_V1.md`](Documentation~/ENGINE_JSON_V1.md)) and gives you:

- `BranchyScript` — a ScriptableObject created from any `.branchy` file (ScriptedImporter) or via **Assets ▸ Branchy ▸ Import Engine JSON…**
- `BranchyRunner` — a small state machine: variables with initial values, `+=`/`-=`/`=` effects, AND/OR/ELSE condition branches, choices, user input, cross-sheet jumps, per-locale text
- **Window ▸ Branchy ▸ Sync** — pulls the latest export from the Branchy Export API with a personal API token (ETag-aware, 304 = nothing to re-import)

## Install

Package Manager ▸ **+** ▸ **Install package from git URL…** and paste:

```
https://github.com/etoile1224/branchy-unity.git
```

To pin a version, add the tag: `https://github.com/etoile1224/branchy-unity.git#v0.1.2`.

Requires Unity 2021.3+ and `com.unity.nuget.newtonsoft-json` (pulled automatically). The **Console Player** sample is under the package's *Samples* tab.

## Use

```csharp
using BranchyStudio;

var runner = new BranchyRunner(script.Document) { Locale = "ko" };
runner.Start();                                  // first node of the first sheet
while (!runner.IsFinished)
{
    foreach (var line in runner.CurrentLines) Show(line.Character, line.Text);
    if (runner.CurrentNode.HasChoices) runner.Choose(PickIndex(runner.CurrentChoiceTexts));
    else if (runner.CurrentNode.IsUserInput) { runner.SubmitInput(Ask()); runner.Advance(); }
    else runner.Advance();
}
```

`runner.Variables.Values` exposes the live variable store; `runner.NodeEntered` / `runner.Finished` are events.

## Sync from Branchy

1. In Branchy: **Settings ▸ API tokens ▸ Create** (scope `export:read`). Copy the `brk_…` token once.
2. In Unity: **Window ▸ Branchy ▸ Sync** → server (`https://api.branchystudio.com`), token, project id, target `.branchy` path → **Sync now**.
3. Use the official HTTPS endpoint. Keep the token private and use a separate output file for each project. Use **Force re-download** after changing locales or deleting the local file.
4. The token lives in `EditorPrefs` on your machine, never in the project. Revoke it from Branchy at any time.

CI alternative (no Unity needed):

```bash
curl -sS -H "Authorization: Bearer $BRANCHY_TOKEN" \
  "https://api.branchystudio.com/api/export/projects/$PROJECT/engine.json" \
  -o Assets/Branchy/script.branchy
```

## Semantics

See [`Documentation~/ENGINE_JSON_V1.md`](Documentation~/ENGINE_JSON_V1.md) §실행 의미론. Short version: effects apply on node entry (and on the chosen choice), condition branches are evaluated top-down and the first true one wins (`ELSE` matches when none above did), `next` may be a node id, another sheet's node id, a sheet **name** (jumps to its first node) or `END`. If two sheets use the same node id, the one in the sheet play is in is meant; another sheet is read only for an id that sheet does not have.

## Status

0.1.2 — resolves repeated node IDs in the current sheet first. Runner verified with Unity 6000.3 tools. See [CHANGELOG.md](CHANGELOG.md) for earlier versions.

## License

MIT — see [LICENSE.md](LICENSE.md).
