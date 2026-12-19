# Native launcher integration

First installation detects the verified launcher in the selected game installation parent and its immediate version directories, then integrates it automatically. A running launcher is left untouched; a pending request is retried automatically by the manager after it exits. Unknown resource versions are preserved. **接入启动器** remains a manual fallback for custom locations. The cube inside the right edge of the start-game pill opens the HTML mod drawer. The original game launch/menu handlers are retained. **加载模组** controls `Loader.Enabled` for the next game process, preserving individual module choices.

The .NET setup helper validates the known Chinese launcher 1.0.2.2 ASAR SHA-256, backs up original resources under the runtime backups directory and appends one guarded local preload require. Unchanged packed entries retain their original bytes. Its own preload integrity blocks are recalculated. Unknown launcher updates, linked paths and running launchers are rejected before modifying resources. No official files or game assets are distributed.

The bridge exposes fixed local actions only. It uses the existing Store and configuration dialogs and validates the adjacent game's bootstrap before changing its master load flag. It performs no network requests.

Uninstall validates the native setup helper against the install catalog, restores the original ASAR only when the current archive matches the calculated adapter or the verified legacy local adapter, then removes matching owned helpers. Modified archives, corrupted backups and running launchers prevent removal of integration helpers; exit the launcher and retry. Backups and module preferences are preserved.

The previous floating launcher companion is not included. A changed launcher build needs separate compatibility validation. International launcher resources have not been verified.
