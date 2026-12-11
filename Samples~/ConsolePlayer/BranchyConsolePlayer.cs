// Branchy Studio sample — plays a BranchyScript with OnGUI.
// Attach to any GameObject, assign a BranchyScript asset, press Play.

using UnityEngine;
using BranchyStudio;

public sealed class BranchyConsolePlayer : MonoBehaviour
{
    public BranchyScript script;
    public string locale = "";

    private BranchyRunner _runner;
    private string _input = "";

    private void Start()
    {
        if (script == null) { Debug.LogError("BranchyConsolePlayer: assign a BranchyScript"); return; }
        _runner = new BranchyRunner(script.Document) { Locale = locale };
        _runner.Start();
    }

    private void OnGUI()
    {
        if (_runner == null) return;
        GUILayout.BeginArea(new Rect(20, 20, Screen.width - 40, Screen.height - 40));
        if (_runner.IsFinished)
        {
            GUILayout.Label("— END —");
            if (GUILayout.Button("Restart")) _runner.Start();
            GUILayout.EndArea();
            return;
        }
        foreach (var line in _runner.CurrentLines)
            GUILayout.Label(string.IsNullOrEmpty(line.Character) ? line.Text : $"{line.Character}: {line.Text}");

        var node = _runner.CurrentNode;
        if (node.HasChoices)
        {
            var i = 0;
            foreach (var text in _runner.CurrentChoiceTexts)
            {
                if (GUILayout.Button(text)) { _runner.Choose(i); break; }
                i++;
            }
        }
        else if (node.IsUserInput)
        {
            _input = GUILayout.TextField(_input);
            if (GUILayout.Button("Submit")) { _runner.SubmitInput(_input); _input = ""; _runner.Advance(); }
        }
        else if (GUILayout.Button("Next")) _runner.Advance();

        GUILayout.Space(12);
        GUILayout.Label("Variables:");
        foreach (var kv in _runner.Variables.Values) GUILayout.Label($"  {kv.Key} = {kv.Value}");
        GUILayout.EndArea();
    }
}
