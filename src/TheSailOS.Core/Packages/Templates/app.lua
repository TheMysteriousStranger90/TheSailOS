-- A list of things to do. It is kept in the file "list.json", which belongs to this package.
local things = {}
local file = io.open('list.json')
if file then
  things = json.decode(file:read('a'))
  file:close()
end

local function save()
  local file <close> = assert(io.open('list.json', 'w'))
  file:write(json.encode(things))
end

local list = ui.column { gap = 4, scroll = true, grow = true }
local left = ui.text { color = 'muted', size = 13 }

local function show()
  list:clear()
  local open = 0
  for i, thing in ipairs(things) do
    if not thing.done then open = open + 1 end
    list:add(ui.row {
      ui.check {
        text = thing.text, checked = thing.done, grow = true,
        change = function(done)
          thing.done = done
          save()
          show()
          if done then sail.notify('Done: ' .. thing.text) end
        end
      },
      ui.button { text = '×', width = 36, click = function() table.remove(things, i) save() show() end },
    })
  end
  left.text = open .. ' of ' .. #things .. ' left'
end

local input = ui.input { hint = 'What is to be done?', grow = true }
local function add()
  if input.value:match('%S') then
    things[#things + 1] = { text = input.value, done = false }
    input.value = ''
    save()
    show()
  end
  input:focus()
end
input.enter = add

ui.show(ui.column { padding = 16, gap = 12,
  ui.row { input, ui.button { text = 'Add', click = add } },
  list,
  left,
})
show()
input:focus()
