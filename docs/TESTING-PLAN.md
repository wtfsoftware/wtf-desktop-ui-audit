# Test Coverage Plan
- 95% line / 90% branch
- ~272 total tests (152 existing + ~120 new)

## Current State
- 64 source files, 29 with zero tests
- 37.9% line, 32.1% branch coverage
- OpenCover shows 0% visited (infrastructure issue)

## Phases
- 0: Fix Coverage Infrastructure (0.5d)
- 1: Easy Wins — pure functions, no I/O, no image processing (1d)
- 2: CodeFix + Reporters (2d)
- 3: VisualAnalysis bitmap files (3d)
- 4: ExternalVisionBackend + SnapshotTester (2d)
- 5: CLI tests (1d)
- 6: Roslyn Analyzer Integration (1d)
- 7: Final Integration (0.5d)

See TESTING-PLAN.md for full details.
