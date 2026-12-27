-- The words after the name of the command come as "...".
local name = ...

local text
if name then
  local file, problem = io.open(name)
  if not file then
    io.stderr:write(problem, '\n')
    os.exit(1)
  end
  text = file:read('a')
  file:close()
else
  text = io.read('a')
end

local counts, order = {}, {}
for word in text:lower():gmatch('[%w\x80-\xff]+') do
  if not counts[word] then order[#order + 1] = word end
  counts[word] = (counts[word] or 0) + 1
end
table.sort(order, function(a, b) return counts[a] == counts[b] and a < b or counts[a] > counts[b] end)

for i = 1, math.min(10, #order) do
  print(string.format('%5d  %s', counts[order[i]], order[i]))
end
