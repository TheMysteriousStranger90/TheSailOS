-- The library "ui": windows for packages. "native" are functions of PackageApp.
local native = ...
local handlers, elements, timers = {}, setmetatable({}, { __mode = 'v' }), {}
local events = { click = true, change = true, enter = true, draw = true, press = true, move = true, release = true, key = true }
local ui = {}

local methods = {}
function methods:add(...)
  for i = 1, select('#', ...) do
    local child = select(i, ...)
    if type(child) ~= 'table' or not rawget(child, '_id') then error('only elements can be added', 2) end
    native.add(rawget(self, '_id'), rawget(child, '_id'))
    local keep = rawget(self, '_keep')
    keep[#keep + 1] = child
  end
  return self
end
function methods:clear() native.clear(rawget(self, '_id')) rawset(self, '_keep', {}) end
function methods:remove() native.remove(rawget(self, '_id')) end
function methods:focus() native.focus(rawget(self, '_id')) end

-- Draws a canvas anew.
local pen = {}
function pen.fill(color) native.fill(color) end
function pen.rect(x, y, width, height, color) native.rect(x, y, width, height, color) end
function pen.circle(x, y, radius, color) native.circle(x, y, radius, color) end
function pen.line(x1, y1, x2, y2, color, width) native.line(x1, y1, x2, y2, color, width or 1) end
function pen.text(x, y, text, color, size) native.text(x, y, tostring(text), color, size or 14) end
function methods:redraw()
  local draw = handlers[rawget(self, '_id')].draw
  if not draw then return end
  pen.width, pen.height = native.size(rawget(self, '_id'))
  if pen.width == 0 then return end
  native.begin(rawget(self, '_id'))
  draw(pen)
  native.finish()
end

local meta = {}
function meta.__index(element, name)
  if methods[name] then return methods[name] end
  if events[name] then return handlers[rawget(element, '_id')][name] end
  return native.get(rawget(element, '_id'), name)
end
function meta.__newindex(element, name, value)
  local id = rawget(element, '_id')
  if events[name] then handlers[id][name] = value native.listen(id, name, value ~= nil)
  elseif name == 'options' then native.options(id, table.unpack(value))
  else native.set(id, name, value) end
end

for _, kind in ipairs { 'column', 'row', 'text', 'button', 'input', 'check', 'choice', 'progress', 'canvas', 'space', 'line' } do
  ui[kind] = function(values)
    if type(values) == 'string' or type(values) == 'number' then values = { text = values } end
    values = values or {}
    local id = native.create(kind)
    local element = setmetatable({ _id = id, _keep = {} }, meta)
    handlers[id], elements[id] = {}, element
    for name, value in pairs(values) do if type(name) == 'string' and name ~= 'value' and name ~= 'index' then element[name] = value end end
    if values.value ~= nil then element.value = values.value end
    if values.index ~= nil then element.index = values.index end
    for _, child in ipairs(values) do
      if type(child) == 'string' then child = ui.text(child) end
      element:add(child)
    end
    return element
  end
end

local root -- keeps everything that can be seen
function ui.show(element) native.show(rawget(element, '_id')) root = element end
function ui.title(text) native.title(text) end
function ui.close() native.close() end
function ui.alert(text) native.ask('notice', tostring(text), '') end
function ui.confirm(text) return native.ask('choice', tostring(text), '') ~= nil end
function ui.prompt(text, value) return native.ask('text', tostring(text), tostring(value or '')) end
function ui.dark() return native.dark() end

local timer = {}
timer.__index = timer
function timer:stop() native.stop(self.id) timers[self.id] = nil end
local function start(seconds, action, again)
  local id = native.start(seconds, again)
  timers[id] = { action = action, again = again }
  return setmetatable({ id = id }, timer)
end
function ui.every(seconds, action) return start(seconds, action, true) end
function ui.after(seconds, action) return start(seconds, action, false) end

package.loaded.ui = ui
_ENV.ui = ui

-- What the desktop calls.
return function(kind, id, ...)
  if kind == 'timer' then
    local one = timers[id]
    if one then
      if not one.again then timers[id] = nil end
      one.action()
    end
    return
  end
  local list = handlers[id]
  if kind == 'size' then
    if elements[id] then elements[id]:redraw() end
  elseif list and list[kind] then
    list[kind](...)
  end
end
