# Bug: L001/L002 group WPF elements by *string* parent name — ancestors "overlap" their own content

- Component: `LayoutGuard.Wpf` (`WpfWalker`, `NoOverlapsRule` L001, `NoClippingRule` L002), also feeds `WPF004`-adjacent geometry
- Version: 1.2.0.0 (`layoutguard doctor`), any host running `check-wpf` / `WpfInspector`
- Severity: makes L001/L002 unusable on real MVVM apps (hundreds of false positives; real findings drown)

## Minimal reproduction

```xml
<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
    <Grid Width="100" Height="100" Background="White"/>
</UserControl>
```

`WpfInspector.CheckUserControl(new ContentControl { Content = root, Width = 200, Height = 120 })` reports:

```text
[Error] L001 UserControl: UserControl (200x120+0+0) overlaps Grid (100x100+50+10)
```

The control and its **own single content** are reported as overlapping siblings. Any containment of
a recorded ancestor in a recorded descendant fires.

## Root cause

1. `WpfWalker.WalkRecursive` records only `Control`/`Panel`/`Shape`; it recurses through template
   plumbing (`Border`, `ContentPresenter`) and — line 146 — **omits `parentNameOverride`** in that
   recursive call, so the override parameter is never actually used:

   ```csharp
   if (!record)
   {
       WalkRecursive(child, results, depth + 1, bounds, root);   // override dropped
       continue;
   }
   ...
   string parentName = parentNameOverride ?? GetElementName(parent);  // -> wrapper type name
   ```

   The next recorded element therefore gets `ParentName = GetElementName(ContentPresenter)`, which
   falls back to the **type name** (`GetElementName` returns the type when `x:Name` is unset — by
   design, for report readability).
2. `NoOverlapsRule.Check` groups siblings by the **string** `c.ParentName ?? "none"`. Every recorded
   element under *any* `ContentPresenter` anywhere in the tree shares the group `"ContentPresenter"`,
   so unrelated subtrees become "siblings" and ancestor/descendant containment reads as overlap.
   MVVM XAML is overwhelmingly unnamed, so on a real app almost everything collapses into a few
   wrapper-named groups.
3. `NoClippingRule` (L002) identifies the "parent" the same way, producing nonsense like
   `DockPanel clipped right (452 > 67)` (compared against an unrelated small element).

## Real-world impact

Running the inspector over a clean 5-file WPF app (ByeDpi Orchestrator, standard MVVM, WPF-UI):
**L001 x177, L002 x246**, all artifacts — while genuine `A11y005` findings (10, all real) sat under
the noise. `MainWindow` findings referenced only `PART_MinimizeButton`/`LayoutRoot` template parts.

## Suggested fix

Give each recorded node object identity during the walk: pass an incrementing id (or the recorded
ancestor `DependencyObject`) down through non-recorded nodes and store it as `ParentId` on
`WpfControlRect`/`ControlRect`; group L001 and resolve L002's parent by `ParentId`, keeping the name
purely for display. WinForms callers can keep `ParentId = ParentName` semantics, so the change is
WPF-walker-local.

## Secondary observation (same runs)

`WPF002 MarginOverflow` variant reports `Button extends beyond right form boundary (1471px vs 520px)`
on a fixed `ResizeMode=NoResize` 520px window with wrapped text — the control can never be 1471px at
runtime. Looks like `DesiredSize` from an unconstrained measure pass is compared to the window width;
the final arrange/render bounds would be correct there.

## Status (2026-11-17): FIXED in-tree

Fixed directly in this repo, with red tests first (see `docs` git-diff, uncommitted at report time):

1. `WpfWalker` — per-instance identity keys (`WalkScope`/`KeyFor`, mirroring
   `ControlWalker.NameScope`); the nearest *recorded* ancestor's key propagates through
   non-recorded template plumbing. Red tests: `CheckUserControl_ControlWithOwnContent_NoPhantomOverlap`,
   `Walk_ChildrenOfDifferentUnnamedContainers_GetDistinctParentKeys`.
2. `NoClippingRule` (L002) — child vs parent compared by `AbsoluteBounds` edges (WPF conversion now
   passes `absoluteBounds`), plus 1px tolerance for independent `int` truncation of edges
   (red test: `NoClipping_Check_OnePixelExceed_IsTruncationNoise`).
3. `WpfWalker.Walk(..., Size? constraint)` — `CheckWindow` measures/arranges at the window size,
   killing the 1471px-vs-520px artifact (red test: `CheckWindow_LongWrappedText_MeasuredAtWindowSize`).

Verification: full suite green (1477 + 42 + 15); repro above now silent; a clean 5-file MVVM app
went L001 177→21, L002 246→1, WPF002 3→0.

### Remaining noise class — also fixed (same day)

The 21 residual L001 were all *inside third-party control templates* — WPF-UI `ToggleSwitch`
(ToggleRectangle/ActiveToggleRectangle/Arc, stacked state layers), `ProgressRing`, `DataGrid`
(PART_LeftHeaderGripper vs header content): named template parts, recorded by design, with
Z-layer stacking that is a platform feature, not an overlap bug.

Resolved by a `IsTemplateChrome` flag: recorded elements instantiated by a template
(`TemplatedParent` set) inherit chrome below a chrome ancestor (covers style-setter content with
no `TemplatedParent`, e.g. the DataGrid select-all button's inner Grid), and `NoOverlapsRule`/
`NoClippingRule` skip chrome. Tests: `CheckUserControl_ControlTemplateChrome_NoPhantomOverlap`
(red first, with an assertion that parts stay recorded so it cannot pass vacuously) +
`CheckUserControl_UserSiblingsStillChecked_AroundChromeSuppression` (guard: app-authored overlap
is still found). On the same MVVM app: **L001 21→0, L002 1→0, zero Errors left.**
Known limit, documented in code: content generated from user `DataTemplate`s carries
`TemplatedParent` too and pauses from L001/L002.

Follow-up (same day): chrome is now excluded from **all** rule inputs at the inspector
conversion point (`WpfInspector`/`AvaloniaInspector` hand rules a chrome-free list;
`report.Controls` keeps everything), removing the residual chrome A11y002/L007/WPF001/WPF005
noise. The same identity-key/chrome/absolute-bounds fixes were ported to `AvaloniaWalker`
(red tests in `AvaloniaWalkerTests`). The checked app now reports zero Errors and only
user-markup advisories.
