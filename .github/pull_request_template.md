## What this changes

<!-- The behaviour that differs, and why it should. -->

## Why

<!-- The reasoning. The diff already says what changed; this is the part a reader needs in six months. -->

## Checklist

- [ ] A test **fails without this change** and passes with it
- [ ] `dotnet build` is clean — warnings are errors here
- [ ] `dotnet test` passes
- [ ] Documentation updated if behaviour or guarantees changed
- [ ] `CHANGELOG.md` updated under `Unreleased`

## If this touches publish or subscription semantics

- [ ] Handlers still run sequentially, in subscription order
- [ ] Every handler exception is still surfaced to the publisher
- [ ] Concurrent subscribe, publish and dispose are covered by a test that exercises the race
- [ ] Benchmark numbers included, if the change is justified by performance
