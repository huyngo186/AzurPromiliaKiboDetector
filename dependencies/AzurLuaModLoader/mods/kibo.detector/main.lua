-- Minimal AzurLua producer for Kibo Detector.
-- Reads the game's special-Kibo tip table and writes a local snapshot only.
-- It does not change AOI, scan distance, HUD settings, or game resources.

local mod = { manages_status = true }

local SAMPLE_INTERVAL = 0.25
local HEARTBEAT_INTERVAL = 1.0
local REQUIRED_SAMPLES = 4

local elapsed = 0
local heartbeat_elapsed = 0
local world_type = nil
local seen_counts = {}
local last_snapshot = nil
local last_error_at = -100
local wall_type = nil
local wall_checked = false

local function safe_log(ctx, message)
  pcall(ctx.log, message)
end

local function unix_time(g)
  if os and os.time then
    local ok, value = pcall(os.time)
    if ok and type(value) == 'number' and value > 0 then return value end
  end
  if g and not wall_checked then
    wall_checked = true
    local ok_type, date_type = pcall(g.find, 'System', 'DateTime')
    if ok_type and date_type then
      local ok_now, now = pcall(g.invoke, date_type, 'get_UtcNow', {})
      if ok_now and now then
        local ok_ticks, ticks = pcall(g.invoke, now, 'get_Ticks', {})
        if ok_ticks and type(ticks) == 'number' then wall_type = date_type end
      end
    end
  end
  if g and wall_type then
    local ok_now, now = pcall(g.invoke, wall_type, 'get_UtcNow', {})
    if ok_now and now then
      local ok_ticks, ticks = pcall(g.invoke, now, 'get_Ticks', {})
      if ok_ticks and type(ticks) == 'number' then
        return math.floor(ticks / 10000000 - 62135596800)
      end
    end
  end
  return 0
end

local function current_scene_id(g, wt)
  if not g or not wt then return nil end
  local ok, id = pcall(function()
    local area_manager = g.get(wt, '<areaManager>k__BackingField')
    if not area_manager then return nil end
    local area_state = g.get(area_manager, 'curAreaState')
    if not area_state then return nil end
    local value = tonumber(g.get(area_state, '_sceneId'))
    if value and value > 0 then return math.floor(value) end
    return nil
  end)
  return ok and id or nil
end

local function current_player_position(g, wt)
  if not g or not wt then return nil end
  local ok, x, y, z = pcall(function()
    local player_manager = g.get(wt, '<playerMgr>k__BackingField')
    local player_unit = player_manager and g.get(player_manager, '<myPlayerUnit>k__BackingField')
    local player_data = player_unit and g.get(player_unit, '<playerData>k__BackingField')
    local map_data = player_data and g.get(player_data, 'mapData')
    local position = map_data and g.get(map_data, 'm_PlayerPosition')
    if not position then return nil end
    local px = g.get(position, 'x')
    local py = g.get(position, 'y')
    local pz = g.get(position, 'z')
    if type(px) ~= 'number' or type(py) ~= 'number' or type(pz) ~= 'number' then return nil end
    if px ~= px or py ~= py or pz ~= pz then return nil end
    return px, py, pz
  end)
  if ok and type(x) == 'number' and type(y) == 'number' and type(z) == 'number' then
    return x, y, z
  end
  return nil
end

local function write_heartbeat(ctx, state, g, wt)
  local text = string.format('#ts=%d\n#state=%s\n', unix_time(g), state)
  local scene_id = current_scene_id(g, wt)
  if scene_id then text = text .. '#map=' .. tostring(scene_id) .. '\n' end
  local x, y, z
  if state == 'world' then x, y, z = current_player_position(g, wt) end
  if x then text = text .. string.format('#player=%.2f,%.2f,%.2f\n', x, y, z) end
  pcall(ctx.write_state, 'heartbeat.txt', text)
end

local function write_targets(ctx, status, rows, g)
  local content = '#status=' .. status .. '\n'
  if status == 'valid' then
    for _, row in ipairs(rows) do
      content = content .. string.format('%s,%.1f,%.1f,%.1f\n', row.id, row.x, row.y, row.z)
    end
  end
  if content ~= last_snapshot then
    last_snapshot = content
    local body = '#updated=' .. tostring(unix_time(g)) .. '\n' .. content
    pcall(ctx.write_state, 'targets.txt', body)
  end
end

local function enumerate_tips(g, wt)
  local ok_manager, manager = pcall(g.invoke, wt, 'get_SpecialMonsterHudManager', {})
  if not ok_manager or not manager then return nil, 'special-Kibo manager unavailable' end

  local ok_tips, tips = pcall(g.get, manager, 'm_MainScreenTipsTargets')
  if not ok_tips or not tips then return nil, 'special-Kibo tips unavailable' end

  local ok_values, values = pcall(g.invoke, tips, 'get_Values', {})
  if not ok_values or not values then return nil, 'tips values unavailable' end

  local ok_enum, enum = pcall(g.invoke, values, 'GetEnumerator', {})
  if not ok_enum or not enum then return nil, 'tips enumerator unavailable' end

  local rows = {}
  local count = 0
  while count < 64 do
    local ok_move, has_next = pcall(g.invoke, enum, 'MoveNext', {})
    if not ok_move then return nil, 'tips enumeration failed' end
    if not has_next then break end

    local ok_current, item = pcall(g.invoke, enum, 'get_Current', {})
    if not ok_current or not item then return nil, 'tip item unavailable' end
    count = count + 1

    local ok_id, raw_id = pcall(g.get, item, 'WorldMapId')
    local id = ok_id and tonumber(raw_id) or nil
    local ok_position, position = pcall(g.get, item, 'RefreshPosition')
    if id and ok_position and position then
      local ok_x, x = pcall(g.get, position, 'x')
      local ok_y, y = pcall(g.get, position, 'y')
      local ok_z, z = pcall(g.get, position, 'z')
      if ok_x and ok_z and type(x) == 'number' and type(z) == 'number'
        and (x ~= 0 or z ~= 0) then
        rows[#rows + 1] = {
          id = math.floor(id), x = x,
          y = (ok_y and type(y) == 'number') and y or 0,
          z = z,
        }
      end
    end
  end
  return rows
end

local function stabilized_rows(rows)
  local current = {}
  for _, row in ipairs(rows) do
    current[row.id] = row
    seen_counts[row.id] = math.min((seen_counts[row.id] or 0) + 1, REQUIRED_SAMPLES)
  end

  for id in pairs(seen_counts) do
    if not current[id] then seen_counts[id] = nil end
  end

  local stable = {}
  for id, row in pairs(current) do
    if seen_counts[id] >= REQUIRED_SAMPLES then stable[#stable + 1] = row end
  end
  table.sort(stable, function(a, b) return a.id < b.id end)
  return stable
end

function mod.on_start(ctx)
  elapsed, heartbeat_elapsed = 0, HEARTBEAT_INTERVAL
  world_type, seen_counts = nil, {}
  last_snapshot = nil
  last_error_at = -100
  wall_type, wall_checked = nil, false
  safe_log(ctx, 'Kibo Detector MVP started; game settings are not modified.')
  local heartbeat_ok = pcall(ctx.write_state, 'heartbeat.txt', '#ts=0\n#state=loading\n')
  local targets_ok = pcall(ctx.write_state, 'targets.txt', '#updated=0\n#status=invalid\n')
  if not heartbeat_ok or not targets_ok then
    safe_log(ctx, 'Could not create initial state files.')
  end
end

function mod.on_tick(ctx, dt)
  local ok, err = pcall(function()
    local step = math.min(tonumber(dt) or 0, 1)
    elapsed = elapsed + step
    heartbeat_elapsed = heartbeat_elapsed + step
    local g = ctx.game
    local ready = false
    if ctx.world_ready then
      local ok_ready, value = pcall(ctx.world_ready)
      ready = ok_ready and value and true or false
    end

    if heartbeat_elapsed >= HEARTBEAT_INTERVAL then
      heartbeat_elapsed = 0
      local state = ready and 'world' or 'loading'
      write_heartbeat(ctx, state, g, world_type)
    end

    if elapsed < SAMPLE_INTERVAL then return end
    elapsed = 0

    if not ready then
      seen_counts = {}
      write_targets(ctx, 'invalid', {}, g)
      return
    end

    world_type = world_type or g.find('Lens.Gameplay.Modules.Azur', 'AzurWorld')
    if not world_type then
      seen_counts = {}
      write_targets(ctx, 'invalid', {}, g)
      return
    end

    local rows, reason = enumerate_tips(g, world_type)
    if not rows then
      seen_counts = {}
      if unix_time(g) - last_error_at >= 5 then
        safe_log(ctx, 'Kibo tips read unavailable: ' .. tostring(reason))
        last_error_at = unix_time(g)
      end
      write_targets(ctx, 'invalid', {}, g)
      return
    end

    write_targets(ctx, 'valid', stabilized_rows(rows), g)
  end)
  if not ok then
    seen_counts = {}
    safe_log(ctx, 'Kibo Detector tick error: ' .. tostring(err))
    write_targets(ctx, 'invalid', {}, ctx.game)
  end
end

function mod.on_stop(ctx)
  local scene_id = current_scene_id(ctx.game, world_type)
  local stopped = string.format('#ts=%d\n#state=stopped\n', unix_time(ctx.game))
  if scene_id then stopped = stopped .. '#map=' .. tostring(scene_id) .. '\n' end
  pcall(ctx.write_state, 'heartbeat.txt', stopped)
  safe_log(ctx, 'Kibo Detector MVP stopped.')
  return true
end

return mod
