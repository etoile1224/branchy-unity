// Branchy Studio — lightweight story runner over an Engine JSON v1 document.
//
//   var runner = new BranchyRunner(script.Document) { Locale = "ko" };
//   runner.Start();                       // first node of the first sheet
//   while (!runner.IsFinished) {
//       foreach (var line in runner.CurrentLines) Show(line);
//       if (runner.CurrentNode.HasChoices) runner.Choose(index);
//       else runner.Advance();
//   }
//
// Pure C# except for Debug.LogWarning (replaceable via `Warn`).

using System;
using System.Collections.Generic;

namespace BranchyStudio
{
    public readonly struct BranchyLine
    {
        public readonly string Character;
        public readonly string Text;
        public readonly string Type;
        public BranchyLine(string character, string text, string type) { Character = character; Text = text; Type = type; }
    }

    public sealed class BranchyRunner
    {
        public BranchyDocument Document { get; }
        public BranchyVariables Variables { get; } = new BranchyVariables();
        public string Locale { get; set; }
        public Action<string> Warn { get; set; } = msg => UnityEngine.Debug.LogWarning(msg);

        public BranchyNode CurrentNode { get; private set; }
        public BranchySheet CurrentSheet { get; private set; }
        public bool IsFinished { get; private set; }

        /// <summary>Fires when a node is entered (after its effects were applied).</summary>
        public event Action<BranchyNode> NodeEntered;
        /// <summary>Fires when the story reaches END.</summary>
        public event Action Finished;

        public BranchyRunner(BranchyDocument document)
        {
            Document = document ?? throw new ArgumentNullException(nameof(document));
        }

        /// <summary>Reset variables and jump to the first node of `sheetId` (or the first sheet).</summary>
        public void Start(string sheetId = null)
        {
            Variables.Reset(Document.Variables);
            IsFinished = false;
            BranchySheet sheet = null;
            if (!string.IsNullOrEmpty(sheetId)) sheet = Document.Sheets.Find(s => s.Id == sheetId || s.Name == sheetId);
            if (sheet == null && Document.Sheets.Count > 0) sheet = Document.Sheets[0];
            if (sheet == null || sheet.Nodes.Count == 0) { Finish(); return; }
            Enter(sheet.Nodes[0], sheet);
        }

        /// <summary>Jump to a node id (keeps variables). If several sheets have the id, the one in the current sheet.</summary>
        public void GoTo(string nodeId)
        {
            var node = Document.FindNode(nodeId, out var sheet, CurrentSheet);
            if (node == null) { Warn?.Invoke($"Branchy: GoTo unknown node \"{nodeId}\""); Finish(); return; }
            Enter(node, sheet);
        }

        /// <summary>
        /// The lines to display for the current node: its own text, then dependents.
        /// A Branch's line is its name, not something a character says — it is not shown.
        /// </summary>
        public IEnumerable<BranchyLine> CurrentLines
        {
            get
            {
                if (CurrentNode == null) yield break;
                var main = CurrentNode.Type == "Branch" ? null : CurrentNode.TextFor(Locale);
                if (!string.IsNullOrEmpty(main)) yield return new BranchyLine(CurrentNode.Character ?? string.Empty, main, CurrentNode.Type);
                if (CurrentNode.Dependents == null) yield break;
                foreach (var d in CurrentNode.Dependents)
                    yield return new BranchyLine(d.Character ?? string.Empty, d.TextFor(Locale), d.Type);
            }
        }

        /// <summary>Choice texts for the current node (localized). Empty when the node has none.</summary>
        public IReadOnlyList<string> CurrentChoiceTexts
        {
            get
            {
                var list = new List<string>();
                if (CurrentNode?.Choices == null) return list;
                foreach (var c in CurrentNode.Choices) list.Add(c.TextFor(Locale));
                return list;
            }
        }

        /// <summary>Pick a choice on a choice node, apply its effects, follow its `next`.</summary>
        public void Choose(int index)
        {
            if (IsFinished || CurrentNode == null) return;
            if (!CurrentNode.HasChoices) { Warn?.Invoke($"Branchy: node \"{CurrentNode.Id}\" has no choices"); Advance(); return; }
            if (index < 0 || index >= CurrentNode.Choices.Count) { Warn?.Invoke($"Branchy: choice index {index} out of range"); return; }
            var choice = CurrentNode.Choices[index];
            Variables.ApplyAll(choice.Effects, Warn);
            Follow(choice.Next);
        }

        /// <summary>
        /// Move on from a non-choice node: evaluate condition branches (first true wins),
        /// otherwise take the first `next`. A UserInput node should have had its value
        /// set via <see cref="SubmitInput"/> first.
        /// </summary>
        public void Advance()
        {
            if (IsFinished || CurrentNode == null) return;
            if (CurrentNode.HasChoices) { Warn?.Invoke($"Branchy: node \"{CurrentNode.Id}\" needs Choose()"); return; }
            if (CurrentNode.HasConditions)
            {
                // First true branch wins. Any earlier true branch would already
                // have returned, so by the time an ELSE branch is reached every
                // previous branch is known to be false.
                foreach (var branch in CurrentNode.Conditions)
                {
                    if (!string.IsNullOrEmpty(branch.Raw)) Warn?.Invoke($"Branchy: node \"{CurrentNode.Id}\" has an unparsed condition \"{branch.Raw}\"");
                    if (Variables.TestBranch(branch, previousBranchesFalse: true)) { Follow(branch.Next); return; }
                }
                Warn?.Invoke($"Branchy: no condition branch matched on node \"{CurrentNode.Id}\"");
                Finish();
                return;
            }
            Follow(CurrentNode.Next);
        }

        /// <summary>Store the player's answer for a UserInput node into its `inputVariable`.</summary>
        public void SubmitInput(string value)
        {
            if (CurrentNode == null || !CurrentNode.IsUserInput) return;
            Variables.Set(CurrentNode.InputVariable ?? $"input_{CurrentNode.InputSlot}", value ?? string.Empty);
        }

        private void Follow(List<string> next)
        {
            if (next == null || next.Count == 0) { Finish(); return; }
            var target = next[0];
            if (target == "END") { Finish(); return; }
            var node = Document.ResolveNext(target, out var sheet, CurrentSheet);
            if (node == null) { Warn?.Invoke($"Branchy: next target \"{target}\" not found"); Finish(); return; }
            Enter(node, sheet);
        }

        private void Enter(BranchyNode node, BranchySheet sheet)
        {
            CurrentNode = node;
            CurrentSheet = sheet;
            Variables.ApplyAll(node.Effects, Warn);
            if (node.Dependents != null) foreach (var d in node.Dependents) Variables.ApplyAll(d.Effects, Warn);
            NodeEntered?.Invoke(node);
        }

        private void Finish()
        {
            if (IsFinished) return;
            IsFinished = true;
            CurrentNode = null;
            Finished?.Invoke();
        }
    }
}
