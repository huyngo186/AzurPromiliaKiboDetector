# AzurLua 0.2.16

Fixes **接入启动器** failing with “路径中具有非法字符” / “Illegal characters in path”. The manager's runtime directory ends in a backslash; the previous hand-built quoted argument made Windows parse the closing quote into the path. Windows command-line quoting now preserves trailing backslashes, spaces, Unicode and embedded quotes correctly.

Regression coverage invokes the actual manager button and captures the child process arguments. The old code was confirmed to reproduce the failure; the fixed code passes the same case and additional Windows argument roundtrips.

Native launcher controls, the mod drawer, master load checkbox and verified-resource backup/restoration remain available. Native integration still targets the verified Chinese launcher 1.0.2.2 resources. Fully exit the official launcher from its system tray before **接入启动器** or uninstalling.

Upgrade with the single EXE installer; existing modules and preferences are preserved. No mods or official launcher archives are bundled. Author horizon8964; MIT.

First installation now automatically detects and integrates the verified official launcher near the selected game EXE. A running launcher is preserved, with an automatic manager retry after it exits. Unsupported resource builds are left unchanged; manual integration remains available for custom locations. No extra launcher selection is required for the supported layout.
