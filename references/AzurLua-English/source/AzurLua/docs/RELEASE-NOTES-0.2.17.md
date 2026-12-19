# AzurLua 0.2.17

Adds **获取模组** to the native launcher drawer and EXE manager. Browse all/uninstalled/installed modules, search names/tags/authors, open usage instructions, download and import independent releases without GitHub login.

The catalog currently lists all seven separately maintained mods. Downloads are constrained to the author's GitHub release assets and verified by SHA-256 plus manifest ID/version. Imports start disabled. Existing modules/configuration are preserved. Download failures do not replace an installed mod.

The online metadata index is cached, with a bundled metadata fallback and existing manual ZIP import. No network request occurs during ordinary manager startup; the catalog connects when opened/refreshed or a ZIP is requested. No access tokens, mod implementations or official launcher resources are bundled.

Automatic first-install native launcher integration, quoted-path fix and verified backup/restoration remain included. Chinese launcher resource compatibility is unchanged. Author horizon8964; MIT.
