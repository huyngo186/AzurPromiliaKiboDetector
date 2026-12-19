# Lua module API

Mods can supply their own configuration page on AzurLua 0.2.19+. See the [configuration UI API](MOD-CONFIG-UI.md) for controls, actions and packaging.

A module ZIP must contain exactly one `mod.ini` and its Lua files. The manager validates paths and imports the module disabled. Duplicate module IDs are rejected.

```ini
[mod]
api=azlua1
id=example.module
name=Example module
version=0.1.0
entry=main.lua
description=A minimal module
depends=
enabled=false
```

```lua
return {
    on_start = function(ctx)
        ctx.log('Started')
    end,
    on_tick = function(ctx, dt)
        if not ctx.world_ready() then return end
        -- Access game-specific Lua only after this readiness gate.
    end,
    on_stop = function(ctx)
        -- Restore only changes still owned by this module.
        return true
    end
}
```

`require` resolves files within the current module. Declare dependencies as comma-separated IDs in `depends`; use `ctx.import(id)` to access their exports. Lifecycle callbacks run on the Unity main thread. The isolated Lua environment has no unrestricted filesystem or network library.

`ctx.setting(key, default)` reads typed INI settings; `ctx.key_down(vk)` reads keyboard state. `ctx.report(state, message)` reports runtime status; set `manages_status=true` on the exported table to manage status after startup. `ctx.write_state(name, text)` writes module output under its own state directory. `ctx.game` exposes the native metadata/field/invocation adapter; game-version-specific modules must validate availability and restore their changes on stop.

`ctx.world_ready()` is available from runtime scripts 0.2.12 onward. Do not obtain lazy game Lua managers in `on_start`; waiting for readiness prevents initialization-order faults during world loading. A stopped/reloaded module should remove callbacks, restore owned values and dispose only its own helper objects. Keep user configuration and private runtime output out of module release ZIPs.
