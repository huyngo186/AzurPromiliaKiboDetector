# Mod-owned configuration UI · schema 1

AzurLua **0.2.19+** supports third-party configuration pages. Put UTF-8 `config.ui.json` beside `mod.ini`. No manifest change or manager registration is required. Both the EXE manager and official-launcher drawer use this entry point.

The descriptor takes priority over legacy dedicated forms. Without it, the previous dedicated forms and generic INI editor remain available. Invalid descriptors produce an error. This interface renders data; it does not execute a mod EXE, DLL, HTML page or script to construct the page.

## Minimal example

```json
{
  "schema": 1,
  "title": "My mod",
  "fields": [
    {"key":"hide_tail","type":"checkbox","label":"Hide tail","default":false}
  ]
}
```

Click **保存配置** and read the value using `ctx.setting('hide_tail', false)`. See the [complete example](examples/config.ui.json) for all six controls and action buttons. The example is configuration data only.

## Fields and limits

Top-level properties: required `schema: 1` and `fields` (1–128 controls), optional `title`, `description`, and `actions` (up to 12 buttons). Controls display in array order.

Every field uses `key`, `type`, optional `label`, `description`, `group`, and `default`. A changed nonempty group inserts a heading. Labels default to the key. Keys match `[a-z0-9][a-z0-9._-]{0,95}`; `revision` is reserved. Keys, including expanded hotkey keys, must be unique.

| Type | Properties | Saved INI value |
| --- | --- | --- |
| `checkbox` | Boolean default recommended; otherwise false | `true` / `false` |
| `number` | Required finite `min`, `max`, `step`; numeric default recommended | Invariant decimal, e.g. `0.25` |
| `integer` | Required integer `min`, `max`, `step`; numeric default recommended | Integer |
| `text` | Optional `max_length` (1–4096, default 256) | Trimmed single line |
| `select` | Required `options: [{"value":"normal","label":"Normal"}, ...]` | Selected `value` |
| `hotkey` | Required `default: {"key":118,"control":false,"alt":false,"shift":false}` | `<key>_vk`, `<key>_ctrl`, `<key>_alt`, `<key>_shift` |

Numbers are bounded to ±1,000,000,000; step is 0.000001–1,000,000,000. Step sets the editor increment, not divisibility. Use up to six fractional places for editor precision. Without a default, number/integer use `min`, text uses an empty string, and select uses its first option. Select has 1–128 unique values (up to 256 characters), with labels up to 160 characters.

Hotkeys use Windows virtual-key codes. Modifier-only and reserved system combinations are rejected. The generic editor checks duplicate bindings in the page and conflicts with other enabled installed mods that declare hotkeys. Legacy TrialParty F8 and FirstPerson F7 bindings are also reserved. Old dedicated editors keep their original conflict rules; migrate other hotkey-bearing mods for consistent checks.

Descriptor size is limited to 64 KiB with bounded nesting. Strings cannot contain CR, LF or NUL. Title/labels: 160 characters; groups: 80; field descriptions: 1000; overall description: 2000. Linked descriptor paths are rejected.

## Save and actions

Values are stored in the installed loader's `config/<mod-id>.ini`, `[options]`, using Windows INI UTF-16 BOM format. All fields are validated before one atomic file replacement. Other keys are preserved. Missing values show defaults. Invalid saved values show defaults with a notice and are not changed until saving. Opening a page does not run mod code or send an action.

Plain **保存配置** does not change `revision`. Each action writes a new GUID `revision`, so the module can recognize repeated requests. Buttons only write settings; the module implements its behavior on its normal tick.

```json
"actions": [
  {"id":"apply","label":"Apply","values":{"action":"apply"}},
  {"id":"restore","label":"Restore","save_fields":false,
   "values":{"action":"restore"}}
]
```

Each button has a unique `id`, optional `label`, and `values` mapping INI keys to **strings**. `save_fields` defaults to true: validate/save pending edits, then override with `values`. With false, pending edits are ignored and saved fields are preserved except explicitly overridden keys, allowing restore/reset while edits are invalid. Actions may set extra keys in their own configuration (e.g. obsolete aliases). They cannot choose another file, supply `revision`, or launch a command. Declared overridden values must remain valid; when changing a hotkey, provide all four expanded keys.

```lua
local revision
return {
  on_start = function(ctx)
    revision = ctx.setting('revision', '') -- do not replay an old request
  end,
  on_tick = function(ctx, dt)
    if not ctx.world_ready() then return end
    local current = ctx.setting('revision', '')
    if current == revision then return end
    revision = current
    local action = ctx.setting('action', '')
    -- Implement supported actions and report the result using ctx.report.
  end
}
```

## Packaging and migration

Manual import accepts the descriptor in a normal mod ZIP. The 0.2.19 online downloader additionally allows exactly `config.ui.json` at the manifest directory and validates it before import. SHA-256, identity, version and path checks remain in force. Other JSON and executable payloads remain rejected by the online catalog. Imports still start disabled.

Older managers cannot render descriptors, and older online downloaders reject ZIPs containing this JSON. Recommend upgrading before online download. Manual import keeps legacy UI behavior. The loader distribution still contains no mod implementations.

FirstPerson 0.1.1 provides its descriptor in its own repository, retaining existing INI keys, F7 and apply/restore behavior. Third-party authors should retain their settings keys and use UTF-8 manifests. If a script uses fixed absolute paths or a separate editor, adapt those readers to the actual installation directory and BOM-aware INI reading. A UI descriptor cannot repair hardcoded runtime paths.
