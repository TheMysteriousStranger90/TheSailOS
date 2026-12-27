-- All sizes are parts of the window, so that the game fits into every one.
local paddle, ball, bricks, score, best, state = 0.5, nil, {}, 0, 0, 'ready'
local held, wide = 0, 1

local file = io.open('best.txt')
if file then best = file:read('n') or 0 file:close() end

local function begin()
  ball = { x = 0.5, y = 0.8, dx = 0.35, dy = -0.6 }
  bricks, score = {}, 0
  for row = 1, 4 do for column = 1, 8 do bricks[#bricks + 1] = { x = (column - 1) / 8, y = 0.08 + row * 0.06, row = row } end end
  state = 'playing'
end

local function lose()
  state = 'lost'
  sail.beep(220, 300)
  if score > best then
    best = score
    local out <close> = assert(io.open('best.txt', 'w'))
    out:write(best)
  end
end

local colors = { '#E0565B', '#E9A23B', '#3FA66B', '#3B82C4' }
local canvas
canvas = ui.canvas { grow = true,
  draw = function(g)
    local w, h = g.width, g.height
    wide = w
    g.fill('surface')
    for _, brick in ipairs(bricks) do g.rect(brick.x * w + 2, brick.y * h + 2, w / 8 - 4, 0.06 * h - 4, colors[brick.row]) end
    g.rect((paddle - 0.09) * w, 0.93 * h, 0.18 * w, 8, 'accent')
    if ball then g.circle(ball.x * w, ball.y * h, 7, 'text') end
    g.text(12, 8, 'Score ' .. score .. '   Best ' .. best, 'muted', 14)
    if state ~= 'playing' then g.text(w / 2 - 110, h * 0.55, state == 'won' and 'You have won! Press space' or 'Press space to play', 'text', 18) end
  end,
  key = function(name, down)
    if name == 'Left' then held = down and -1 or 0
    elseif name == 'Right' then held = down and 1 or 0
    elseif name == 'Space' and down and state ~= 'playing' then begin() end
  end,
  move = function(x) paddle = x / wide end,
  press = function() if state ~= 'playing' then begin() end end,
}

local function tick(time)
  paddle = math.max(0.09, math.min(0.91, paddle + held * 0.9 * time))
  if state == 'playing' then
    ball.x, ball.y = ball.x + ball.dx * time, ball.y + ball.dy * time
    if ball.x < 0.01 or ball.x > 0.99 then ball.dx = -ball.dx ball.x = math.max(0.01, math.min(0.99, ball.x)) end
    if ball.y < 0.02 then ball.dy = math.abs(ball.dy) end
    if ball.dy > 0 and ball.y > 0.91 and ball.y < 0.96 and math.abs(ball.x - paddle) < 0.1 then
      ball.dy = -math.abs(ball.dy)
      ball.dx = (ball.x - paddle) * 6
    end
    for i, brick in ipairs(bricks) do
      if ball.x > brick.x and ball.x < brick.x + 1 / 8 and ball.y > brick.y and ball.y < brick.y + 0.06 then
        table.remove(bricks, i)
        ball.dy = -ball.dy
        score = score + 5 * (5 - brick.row)
        sail.beep(440 + 110 * brick.row, 30)
        break
      end
    end
    if #bricks == 0 then state = 'won' elseif ball.y > 1 then lose() end
  end
  canvas:redraw()
end

ui.show(canvas)
canvas:focus()
local last = os.clock()
ui.every(0.03, function()
  local now = os.clock()
  tick(math.min(0.1, now - last))
  last = now
end)
