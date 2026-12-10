# Mutation testing

Line and branch coverage say which code the tests *run*. Mutation testing asks a harder question: if the code
were subtly wrong, would a test notice? [Stryker.NET](https://stryker-mutator.io/) edits the core (flips a `<` to `<=`,
empties a string, removes a statement) and re-runs the unit tests. A mutant that no test fails on has *survived*. An *equivalent* mutant is a change that cannot alter what the code does, so no test can catch it.

Words used below: *fold* (older entries merged into one summary per Kerbin day), `Cap` (the 5,000-entry limit), *bucket* and *level*
(how wide a folded day is) are explained under "Bounded" in the [README](../README.md).

This is a report, not a gate. The score is not a release criterion; what matters is why each group survived.

## How to run it

```sh
cd tests/Scribe.Tests
dotnet tool install -g dotnet-stryker --version 4.8.1   # 4.8.1 is the one used below; the latest needs a newer SDK
dotnet stryker                                          # reads stryker-config.json; reports in StrykerOutput/
```

Only the core (`Source/Core`, plain C#, no KSP types) is mutated. The KSP module cannot be unit tested without the
game; the in-game rounds cover it (see [TESTING.md](TESTING.md)).

## Result (24 November 2026, Stryker.NET 4.8.1)

Measured on commit `d1f8730` (24 November). It has not been re-run since: the fix of 10 December (the `name` and `scene` keys) touched `ScribeRules.cs`, so the score below describes the code as it was then.

| | 23 Nov (53 tests, 344 mutants) | 24 Nov, 0.1.0 core (91 tests, 367 mutants) | 24 Nov night, core of 0.1.1 (138 tests, 421 mutants) |
|---|---|---|---|
| Not tested (compile errors, already-covered blocks, no coverage) | 84 | 88 | 94 |
| Tested | 260 | 279 | 327 |
| Killed (incl. timeouts) | 194 | 249 (11 timeouts) | 316 (9 timeouts) |
| Survived | 66 | 30 (plus 7 with no coverage) | 11 (0 with no coverage) |
| **Mutation score** | 72.39 % | 87.06 % | **96.64 %** |

The middle column is the 0.1.0 core; the last one is the 0.1.1 core (it has more code: schema version, contract and role
fields), measured on `master` plus `SurvivorTests.cs`. Before that file the 0.1.1 core scored 87.77 % (320 tested, 40 survivors
or without coverage).

The jump from 72 to 87 comes from `tests/Scribe.Tests/BoundaryTests.cs`, written from the table below: the exact window and
lookback of the grouping, the cap at `Cap` and `Cap + 1`, the shape of a fold, every field after a round trip, and properties
over random sequences (the cap holds, nothing is lost). `tests/Scribe.Tests/SurvivorTests.cs` closes most of the rest: null
arguments of `RecordBalance`/`RecordEvent`, the fold at exactly `Cap`, the "10 % extra", the doubling of the buckets, the last
fold levels (one summary; days merged), `BodyAt(0)`, the keys of `LedgerStore.Load`, a text line with no key, and the first
facility message.

Unit-test coverage of the core: 100 % of lines, 94.9 % of branches (24 Nov, before `SurvivorTests`). `tools/check-coverage.py`
keeps a floor of 90 % and 80 % in CI.

## What survived, and why (the table is the 23 November one)

The "Real gap" verdicts are those of 23 November. `BoundaryTests.cs` and `SurvivorTests.cs` closed them afterwards; what is still open is the next table.

| Group | Where | What it means | Verdict on 23 Nov |
|---|---|---|---|
| Default values of `Entry` fields (`Type = ""`, `Reason = ""`, `Vessel = ""`, `Body = ""`) | `ScribeCore.cs` 21-26 | Every code path sets these fields explicitly, so the default is never read. | Equivalent mutants: no test can tell. Harmless. |
| Boundary operators (`<` vs `<=`) in the group window and lookback | 93, 96, 99 | No test puts two events exactly `GroupWindow` seconds apart, or exactly `GroupLookback` entries back. | **Real gap**: add boundary tests. |
| Boundary operators in the cap check | 115, 124, 125 | The tests exceed the cap by a margin; none sits exactly on it. `Count == Cap` must not prune. | **Real gap**: add a test at `Cap` and at `Cap + 1`. |
| Fold arithmetic (`Cap / 10`, `Math.Max`, `Math.Min`) | 126, 131 | The tests prove the cap and the sums survive a prune, not how many entries a prune folds. | **Real gap** only if the "fold at least 10 %" figure is a promise; today it is an implementation detail. |
| Fold levels and bucket keys | 138-160 | The tests check totals and the final count after folding, not the shape of the result (which day a summary lands on, whether the type is kept at level 20 or merged at 41, the `folded N` text, the `bucket` doubling). | **Real gap**: the shape of the folded ledger is what a reader of `ledger.txt` sees. A shape test would pin it. |
| Serialization of optional fields (`type`, `vessel`, `body`, `text`) | 175-181 | A round trip does not fail when a field is dropped or when an empty field is written. | **Real gap**, and the cheapest to close: compare every field after a round trip, and assert that empty fields are omitted. |
| `IsBalance` | 32 | The test data does not tell `funds`/`science`/`reputation` apart from other types where it matters. | **Real gap**, small. |
| `Unescape` edge cases and `Escape` of `\r` | 249-260 | A trailing backslash and a lone `\r` are never round-tripped. | **Real gap**: affects a vessel name with unusual characters. |
| Rules: initial `lastAt = -10f` and `<` vs `<=` on the repeat window | `ScribeRules.cs` 52, 56 | The first message is never tested right at the window edge. | Boundary; harmless in play, cheap to test. |
| `NoCoverage` (8) | 71, 72, 107, 125 | Strings of constructors and one early `return` the tests never reach. | Same family as the defaults above, plus one reachable `return` at 125. |

Nothing here is a bug in the mod: the tests pass and, so far, the in-game rounds agree. The survivors say where the tests are
weaker than the 100 % line coverage suggests: **boundaries and the shape of the folded ledger**.

## Still open after the new tests (11 survivors, none a bug)

| Line (`ScribeCore.cs` at `d1f8730`) | Mutant | Why it stays |
|---|---|---|
| 27, 28 | defaults of `Entry.Vessel`, `Entry.Body` | Equivalent: every path sets the fields. |
| 141 | `Count > Cap` to `>=` in `Add` | Equivalent: `Prune` returns at once when `Count <= Cap`. |
| 150 | `Cap < 1` to `<= 1` | Equivalent: it sets 1 to 1. |
| 165 (4 mutants) | the type part of the key and of the summary at level 41 | Hypothesis: equivalent. The mutants only change when the types merge, and the loop keeps going until one entry is left, so the final ledger is the same. Not proven mutant by mutant. |
| 186 (2 mutants) | the jump from level 20 to level 40 | Pinning it would freeze an implementation detail (only a tiny cap with days 2^20 buckets apart reaches it). `Prune_with_a_cap_of_one_and_days_apart...` runs it but cannot tell the level. |
| 194 | `"R"` to `""` in `Num` | Equivalent on .NET 8 (the default `double.ToString()` is the shortest round-trip form). On the game's Mono the `"R"` may matter (not checked); the round-trip test `A_double_that_needs_seventeen_digits...` would catch it there, but Stryker runs on .NET 8. |

The module (`Source/ScribeModule.cs`) is not mutated; the in-game rounds cover it.
