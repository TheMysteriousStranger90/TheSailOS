-- Runs in each new Lua before anything of a user. It takes away what could stop the system or go around the permissions,
-- and puts something harmless in its place. "native" are functions of LuaMachine, which nothing else can reach.
local native = ...
local type, select, rawget, error = type, select, rawget, error
local metatable_of, traceback = debug.getmetatable, debug.traceback

-- Who has to stop must not go on after the next "pcall".
local stopping = native.stopping
local function go_on(ok, ...)
  if not ok and stopping() then error((...), 0) end
  return ok, ...
end
local try, try_with = pcall, xpcall
function pcall(...) return go_on(try(...)) end
function xpcall(...) return go_on(try_with(...)) end

-- Every coroutine has a watchman of its own.
local create, resume_one, close = coroutine.create, coroutine.resume, coroutine.close
local function resume(...) return go_on(resume_one(...)) end
coroutine.resume = resume
local function pass(co, ok, ...)
  if ok then return ... end
  close(co)
  error((...), 0)
end
function coroutine.create(f)
  local co = create(f)
  native.watch(co)
  return co
end
function coroutine.wrap(f)
  local co = coroutine.create(f)
  return function(...) return pass(co, resume(co, ...)) end
end

-- The collector would run these where nothing can end them.
local set_metatable = setmetatable
function setmetatable(t, meta)
  if type(meta) == 'table' and rawget(meta, '__gc') ~= nil then error("'__gc' is not supported here, use '__close'", 2) end
  return set_metatable(t, meta)
end

-- The functions of the engine count without a watchman. With metamethods a table may say that it has any length, so such
-- tables take the slow way in Lua, which can be ended.
local function is_plain(t)
  if type(t) ~= 'table' then return true end
  local meta = metatable_of(t)
  return meta == nil or (rawget(meta, '__index') == nil and rawget(meta, '__newindex') == nil and rawget(meta, '__len') == nil)
end
local insert, remove, move, sort, unpack = table.insert, table.remove, table.move, table.sort, table.unpack
function table.insert(t, ...)
  if is_plain(t) then return insert(t, ...) end
  local size = #t
  if select('#', ...) == 1 then t[size + 1] = (...) return end
  local place, value = ...
  if place < 1 or place > size + 1 then error("bad argument #2 to 'insert' (position out of bounds)", 2) end
  for i = size, place, -1 do t[i + 1] = t[i] end
  t[place] = value
end
function table.remove(t, place)
  if is_plain(t) then if place == nil then return remove(t) end return remove(t, place) end
  local size = #t
  place = place or size
  local value = t[place]
  for i = place, size - 1 do t[i] = t[i + 1] end
  if place <= size then t[size] = nil end
  return value
end
function table.move(from, first, last, place, to)
  to = to or from
  if is_plain(from) and is_plain(to) and math.type(first) and math.type(last) and last - first < 1000000 then return move(from, first, last, place, to) end
  if place > last or place <= first or to ~= from then for i = 0, last - first do to[place + i] = from[first + i] end
  else for i = last - first, 0, -1 do to[place + i] = from[first + i] end end
  return to
end
function table.sort(t, ...)
  if not is_plain(t) then error('a table with metamethods cannot be sorted', 2) end
  return sort(t, ...)
end
function table.unpack(t, first, last)
  if is_plain(t) then return unpack(t, first or 1, last or #t) end
  local copy, size = {}, 0
  for i = first or 1, last or #t do size = size + 1; copy[size] = t[i] end
  return unpack(copy, 1, size)
end
table.create = nil

-- One line of a pattern could search for hours in the engine.
for _, name in ipairs { 'find', 'match', 'gmatch', 'gsub', 'rep' } do string[name] = native[name] end
string.dump = nil
function table.concat(t, separator, first, last)
  if type(t) ~= 'table' then error("bad argument #1 to 'concat' (table expected, got " .. type(t) .. ')', 2) end
  first, last = first or 1, last or #t
  local copy = t
  if not is_plain(t) then
    copy = {}
    for i = first, last do copy[i] = t[i] end
  end
  return native.concat(copy, separator or '', first, last)
end

-- Only text: compiled code is not checked by the engine.
local load_text = load
function load(chunk, name, mode, ...)
  if type(chunk) == 'function' then
    local parts, size = {}, 0
    for part in chunk do
      if part == '' then break end
      size = size + #part
      if size > native.longest then return nil, 'the text is too long' end
      parts[#parts + 1] = part
    end
    chunk = table.concat(parts)
  end
  if type(chunk) == 'string' and #chunk > native.longest then return nil, 'the text is too long' end
  if select('#', ...) > 0 then return load_text(chunk, name or '=(load)', 't', (...)) end
  return load_text(chunk, name or chunk, 't')
end

-- Other files of the same program.
local loaded, loading = { _G = _G, string = string, table = table, math = math, utf8 = utf8, coroutine = coroutine }, {}
function require(name)
  if type(name) ~= 'string' then error("bad argument #1 to 'require' (string expected)", 2) end
  if loaded[name] ~= nil then return loaded[name] end
  if loading[name] then error("'" .. name .. "' needs itself", 2) end
  local text, place = native.read_module(name)
  if not text then error("there is no module '" .. name .. "'", 2) end
  local run, problem = load_text(text, '@' .. place, 't')
  if not run then error(problem, 0) end
  loading[name] = true
  local result = run(name, place)
  loading[name] = nil
  loaded[name] = result == nil and true or result
  return loaded[name]
end
function dofile(name)
  local text = native.read_file(name)
  local run, problem = load_text(text, '@' .. name, 't')
  if not run then error(problem, 0) end
  return run()
end
loadfile = nil
package = { loaded = loaded }

function collectgarbage(option)
  if option == 'count' then return native.used() end
  return 0
end

local date, clock = os.date, os.clock
os = { clock = clock, time = native.time, difftime = function(a, b) return a - b end, getenv = native.getenv, exit = native.exit, remove = native.remove, rename = native.rename }
function os.date(format, time)
  format, time = format or '%c', time or native.time()
  if format:sub(1, 1) == '!' then return date(format, time) end
  return date('!' .. format, time + native.zone())
end

function print(...)
  local parts = {}
  for i = 1, select('#', ...) do parts[i] = tostring((select(i, ...))) end
  native.print(table.concat(parts, '\t') .. '\n')
end
warn = function() end
debug = { traceback = traceback }
