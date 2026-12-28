# Changelog

## [0.1.2] - 2026-12-26
- When two sheets use the same node id, a `next` and `BranchyRunner.GoTo` now mean the node in the sheet play is in; the other sheets are read only for an id that sheet does not have. This is what the Branchy app does. Before, the first sheet that had the id won, so a story could jump to another sheet.
- `BranchyDocument.FindNode` and `ResolveNext` take an optional sheet to read first. Calls without it behave as before.

## [0.1.1] - 2026-12-13
- A variable that was never declared or written reads as 0 in a numeric comparison (`score >= 0` is true), as in the Branchy simulator. It used to read as empty text.
- `+=` / `-=` on a boolean variable keep it a boolean.
- `BranchyRunner.CurrentLines` no longer shows a Branch's name as a line.

## [0.1.0] - 2026-12-11
- First public release: Engine JSON v1 importer (`.branchy`), `BranchyRunner`, `Window ▸ Branchy ▸ Sync`, Console Player sample.
