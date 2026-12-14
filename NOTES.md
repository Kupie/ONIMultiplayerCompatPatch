# Verification notes for 1.1.0

## December 14, 2026

Checked against [ONI Together v0.8.2, e9ed391](https://github.com/Lyraedan/Oxygen_Not_Included_Together/tree/e9ed391b827732ddf436853ced17c29027da8f2f).
Built Together and its packed API from a temporary copy of the local main checkout.
The compatibility project compiled with the installed game assemblies against both that
API and NuGet 0.8.1. The release uses the published package.

## Research Queue

- The installed Research Queue and Together both use boolean Harmony prefixes for
  `ResearchEntry.OnResearchClicked`. A first-priority client prefix sends one explicit
  replace, append or remove request and returns false. Harmony skips the other boolean
  prefixes. This also handles `OnResearchCanceled`. Host and offline clicks pass through.
- `ResearchQueueEditPacket` has a new type name because Together derives packet IDs from
  type names. The old request only contained a technology ID. The new request includes
  an action byte, so a repeated remove cannot turn into an append.
- On the host, appending calls the game's patched `AddTechToQueue` to include prerequisites.
  Removing a queued item follows its queued `unlockedTech` descendants and preserves
  unrelated entries. Calling `SetActiveResearch` triggers Together's existing broadcast.
- Together's [ResearchStatePacket](https://github.com/Lyraedan/Oxygen_Not_Included_Together/blob/v0.8.2/ONI_Together/Networking/Packets/World/ResearchStatePacket.cs)
  receives the full queue but clears the local queue and selects only the clicked tech.
  The compatibility prefix defers that selection while Together processes unlocks and
  clears highlights. The postfix restores the ordered list, activates its first item and
  updates queued entries. An empty list clears active research. An active-only packet
  follows Together's fallback. The game returns a copy from `GetResearchQueue()`, so
  restoration writes to the actual `queuedTech` list.
- The regression executable uses Harmony 2.4.2 and compiles Together's `ResearchEntryPatch`,
  `ResearchPatch` and `ResearchStatePacket` directly from the checkout. It serializes requests
  and replies between simulated peers. It exercises normal and Shift-clicks, cancellation,
  transitive removal, empty queues, late join, unlocks, order, host and offline behavior.
  Unity, transport, the game and the third-party Research Queue handlers are test doubles.

## Other modules

Inspected the installed Workshop DLLs for `MoveThisHere.DeconstructableHaulingPoint.OnDeconstruct`,
`SignsTagsAndRibbons.SelectableSign.SetVariant(string)`, `Scaffolds.DeconstructableScaffold.OnDeconstruct`
and scaffold timer methods and fields. The game still exposes `BuildTool.TryBuild(int)`.
Together's build postfix reads instant-build mode, and its slider handler supports
`ISingleSliderControl`. All three modules continue to use cell addressing across grid layers.

## Remaining host and client playtest

Use a disposable save. Confirm both peers report Research Queue sync enabled in Player.log.

1. Queue two independent branches from different peers. Compare order numbers and active
   research. Cancel a shared prerequisite. Confirm unrelated work remains. Complete a tech,
   empty the queue, save, reload and rejoin. Check the queue again after opening the screen.
2. Place a scaffold from each peer. Try Remove, timed removal and copied settings with
   different local durations. Confirm each scaffold disappears once.
3. Place a hauling point, change capacity and fill it to trigger removal.
4. Change sign variants in both directions and check a blueprint placement.

## Historical investigation

## Update 2026-08-29: fixed a live bug - Scaffolds' "Remove" button didn't sync (deconstruct order did)

Reported from actual play: using the custom "Remove" user-menu button on a Scaffold didn't sync to
other peers, but deconstructing it via ONI Together's own vanilla deconstruct-order sync did.

Root cause, confirmed from source: `ScaffoldConfig.cs` sets
`public static ObjectLayer ObjectLayer = ObjectLayer.FillPlacer;` (with the mod author's own comment
"This layer doesn't seem to be used anywhere else... hopefully") and assigns it to
`scaffoldDef.ObjectLayer` - Scaffold is deliberately placed on `ObjectLayer.FillPlacer`, not
`ObjectLayer.Building`. `Infrastructure.CellAddressing.FindBuildingAt` hardcoded a lookup against
`Grid.Objects[cell, (int)ObjectLayer.Building]`, so on the receiving peer it silently found nothing
for a Scaffold - the "Remove" button's `CellMethodInvokePacket` (via `CellMethodRelay`, patched onto
`DeconstructableScaffold.OnDeconstruct`) was being sent correctly, it just could never find its
target to replay the call against. The vanilla deconstruct order worked because ONI Together
addresses buildings through its own `NetworkIdentity`/NetId system there, not through this lookup.

This affected every cell-addressed packet in the mod, not just Scaffolds' deconstruct sync -
`ScaffoldSelfDestructTogglePacket` and `SignVariantChangePacket` used the same helper. Fixed by
replacing the hardcoded-layer lookup with `CellAddressing.FindBuildingWithComponentAt(cell, type)`,
which scans every `ObjectLayer` at the cell for a GameObject carrying the expected component type
instead of assuming any particular layer - this is layer-agnostic by construction, so it can't
recur for some other custom mod building that also picks an unusual `ObjectLayer`. All three call
sites (`CellMethodInvokePacket`, `ScaffoldSelfDestructTogglePacket`, `SignVariantChangePacket`) were
updated. SignsTagsAndRibbons' sign buildings don't appear to override `ObjectLayer` (so were
probably fine on the old hardcoded lookup already, defaulting to `ObjectLayer.Building`), and
MoveThisHere's `HaulingPoint` likewise doesn't override it - but there's no reason to leave either
on the fragile assumption now that the general fix exists.

**Not yet re-verified live** - the theory fits the reported symptom exactly (send succeeds, receive
silently no-ops) and the fix compiles clean, but this specific scenario (Remove button, host+client)
should be the first thing re-tested.
