# Validation and limits

Version 0.2.19 · horizon8964 · 2026-11-29

Online update fixtures cover version ordering, hashes, paths, IDs, dependencies, configuration and preset retention, switch preservation, concurrent edits, file rollback, stop timeouts, disconnected/restarted game sessions, dependent stop/resume ordering and legacy defaults. Catalog UI and launcher DOM fixtures exercise updates. Updates require a connected runtime or a stopped game. Old files remain in backups; a script that fails after startup is not automatically rolled back.

Manager window fixtures cover default Insert, hidden tray startup, activation, window reuse, close-to-tray, key conflicts, custom chords, disabled shortcuts and persistence.

Vehicle UI coverage includes catalog schema/local-resource validation, saved selection, atomic command rejection, native runtime receipts, and ready/creating/active/loading states. The separate vehicle mod was tested interactively for ground and flight models, movement, T dismount and restoration; this does not establish compatibility with every vehicle, region or game update. The native loader/runtime are unchanged.

The Windows x64 native runtime has loaded through the XInput bootstrap and executed isolated Lua modules on the Unity main thread. Module dependency order, failure isolation, start/stop/reload receipts and shared status-file replacement have regression coverage.

The native readiness gate checks world, player unit, player data and controlled entity before accessing game Lua. This corrected a startup failure with enabled mods; the user confirmed cold entry into the open world with the four pre-existing optional mods enabled. The new first-person module follows the same readiness contract and has separate cold-start regression coverage.

The first-person camera was tested interactively. Initial neck offset, movement follow and hollow-body view defects were corrected with head/neck anchoring, horizontal-only forward offset and render-stage position correction. Separate head/hair renderers and head-weighted attachments in mixed clothing use reversible render changes. The original skeleton and collision are preserved. The user confirmed the revised result. Other characters and unusual animation/cinematic paths remain to be tested individually.

Three-slot local replacement, switching, skills, damage, hotkey restoration, continued control after enemy defeat, the two documented outfits, close-angle visibility, and UID/name photo-display changes have received user testing in prior sessions. Automated tests cover ownership restoration, external writers, missing party slots, loadouts, configurable keys, render callbacks and UI configuration.

This release changes installation to a loader-only payload. Fresh installation must produce an empty mod directory, no module defaults and an empty enabled map. Upgrade tests preserve existing modules and preferences. Release validation includes exact installer payload hashes, standalone EXE extraction, Windows PowerShell 5.1 installation, rollback, hash-checked uninstall and independent mod import in the disabled state. The accompanying TEST-REPORT.json records final artifact checks.

Only the Chinese game client has been verified. Selecting an international EXE successfully does not establish runtime/API compatibility. Local character levels and equipment do not establish which values the server uses for final damage calculation. No game resources or personal runtime logs/configuration are included in the release or public source archive.

Native launcher 0.2.18 validation covers actual ASAR fixtures, unchanged packed content and updated preload integrity, repeat installation/removal, forged/corrupt backup and foreign-update preservation, real browser DOM behavior and native bridge boundaries. The final single EXE was tested for installer/uninstaller ordering, restoration before helper deletion, safe abort and retry. Launcher integration is limited to the verified resource hash; it is auto-detected for verified adjacent installation layouts, with a manual fallback.

0.2.18 additionally captures argv from the actual manager button child process using the same trailing runtime-directory separator as AppDomain.BaseDirectory. The prior release was confirmed to append a literal quote to the path; the fix passes this reproduction and native Windows roundtrips for empty, quoted, Unicode and trailing-backslash arguments.

Automatic first-install coverage includes versioned adjacent discovery, no-selection integration, original restoration on uninstall, busy-launcher pending state, actual manager retry after exit, and unsupported-resource preservation. The live local upgrade preserved all module/config bytes and choices; the user confirmed normal operation.

Online catalog coverage: seven real anonymous public GitHub downloads with pinned SHA-256, catalog/schema/URL constraints, manifest identity/version checks, malicious archive and overwrite rejection, offline metadata fallback, native HTML gallery interactions, standalone WinForms background download behavior, and the real bridge RPC. All imported fixture modules remained disabled.

0.2.18 adds trusted padding/edge pointer coverage and actual Electron native-region diagnosis. The overlapping official header drag rectangle is excluded while the drawer is open; an uncovered strip retains dragging. The user confirmed the final behavior. Checkbox disabled recovery, both toggle directions and stale state reads are covered by the DOM fixture. Temporary native probes and event logging were stopped and excluded from public artifacts.

0.2.19 adds generic third-party descriptor tests: discovery and priority over legacy forms, six control types, actual form editing/key capture, invariant atomic saving, unknown-key preservation, action revision/no-replay behavior, restore without pending edits, generic/legacy hotkey conflicts, corrupted saved values and malformed descriptors. The downloader accepts a validated descriptor and rejects invalid, misplaced or oversized ones before import. The supplied PartsHide source was read as data; its Lua and EXE were not executed. Its separate adapter covers twenty switches and four obsolete aliases. No game-side PartsHide behavior is claimed.
