# Changelog

## [0.1.1] - 2026-12-13
- A variable that was never declared or written reads as 0 in a numeric comparison (`score >= 0` is true), as in the Branchy simulator. It used to read as empty text.
- `+=` / `-=` on a boolean variable keep it a boolean.
- `BranchyRunner.CurrentLines` no longer shows a Branch's name as a line.

## [0.1.0] - 2026-12-11
- First public release: Engine JSON v1 importer (`.branchy`), `BranchyRunner`, `Window ▸ Branchy ▸ Sync`, Console Player sample.
