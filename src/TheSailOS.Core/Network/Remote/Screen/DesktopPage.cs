using System.Net;

namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// The page that shows the desktop: one script without anything from elsewhere. It unpacks what <see cref="ScreenEncoder"/>
/// has packed, and reports the mouse, the keyboard, fingers and the clipboard.
/// </summary>
internal static class DesktopPage
{
    /// <summary>In addition to <see cref="StatusPage.Style"/>, whose colours it uses.</summary>
    public const string Style = """
        html, body { height: 100%; overflow: hidden; overscroll-behavior: none }
        body { display: flex; flex-direction: column; height: 100dvh; background: var(--water) }
        #bar { gap: 6px; padding: 6px clamp(8px, 2vw, 20px); flex: none; font-size: 15px }
        #bar img { width: 26px; height: 26px }
        #bar h1 { flex: none; margin: 0 4px 0 2px; font-size: 17px }
        #bar #user { flex: 1; overflow: hidden; text-overflow: ellipsis; white-space: nowrap }
        #bar button span { color: inherit }
        #bar button { display: inline-flex; align-items: center; gap: 8px; padding: 6px 12px; border-color: transparent; font-weight: 500 }
        #bar button:hover { border-color: var(--line) }
        #bar button[aria-pressed=true] { background: var(--sail); color: #fff }
        #bar button:disabled { opacity: .7; cursor: default }
        #bar svg { width: 19px; height: 19px; fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round }
        #stage { position: relative; flex: 1; width: 100%; max-width: none; margin: 0; padding: 0; min-height: 0; overflow: hidden; touch-action: none; user-select: none; -webkit-user-select: none; -webkit-touch-callout: none }
        canvas { position: absolute; transform-origin: 0 0; background: #000 }
        #keys { position: absolute; left: 0; top: 0; width: 1px; height: 1px; padding: 0; border: 0; opacity: 0; resize: none; font-size: 16px; caret-color: transparent }
        #keys:focus-visible { outline: none }
        #note { position: absolute; inset: 0; display: grid; place-content: center; justify-items: center; gap: 18px; padding: 24px; background: color-mix(in srgb, var(--water) 82%, transparent); text-align: center }
        #note[hidden] { display: none }
        #note p { max-width: 34ch; margin: 0; font-size: 20px }
        #keyboard { display: none }
        @media (pointer: coarse) { #bar #keyboard { display: inline-flex } }
        @media (max-width: 860px) { #bar button span, #bar h1 { display: none } #bar button { padding: 9px 11px } }
        :fullscreen #bar { display: none }
        """;

    public const string Script = """
        'use strict';
        const get = id => document.getElementById(id);
        const stage = get('stage'), canvas = get('screen'), keys = get('keys'), note = get('note'), again = get('again');
        const context = canvas.getContext('2d', { alpha: false });
        const isMac = /Mac|iPhone|iPad/.test(navigator.platform);
        let socket = null, image = null, pixels = null, width = 0, height = 0;
        let isViewOnly = false, hasEnded = false, tries = 0;

        // The picture. The operations are described at ScreenEncoder.
        const table = new Uint32Array(64);
        const black = 0xFF000000;

        function unpack(data, place) {
          while (place < data.length) {
            const left = data[place] | data[place + 1] << 8, top = data[place + 2] | data[place + 3] << 8;
            const columns = data[place + 4] | data[place + 5] << 8, rows = data[place + 6] | data[place + 7] << 8;
            place += 8;
            table.fill(0);
            let before = black;
            for (let y = top; y < top + rows; y++) {
              let at = y * width + left;
              const end = at + columns;
              while (at < end) {
                const operation = data[place++];
                if (operation >= 0x80 && operation < 0xE0) {
                  let run = (operation & 31) + 1;
                  if (run === 31) run = 31 + data[place++];
                  else if (run === 32) { run = 287 + (data[place] | data[place + 1] << 8); place += 2; }
                  if (operation < 0xA0) pixels.fill(before, at, at + run);
                  else if (operation < 0xC0) pixels.copyWithin(at, at - width, at - width + run);
                  at += run;
                  before = pixels[at - 1];
                  continue;
                }
                if (operation < 0x40) before = table[operation];
                else {
                  let red, green, blue;
                  if (operation === 0xE0) { red = data[place]; green = data[place + 1]; blue = data[place + 2]; place += 3; }
                  else {
                    red = (before & 255) + (operation >> 4 & 3) - 2 & 255;
                    green = (before >> 8 & 255) + (operation >> 2 & 3) - 2 & 255;
                    blue = (before >> 16 & 255) + (operation & 3) - 2 & 255;
                  }
                  before = (black | blue << 16 | green << 8 | red) >>> 0;
                  table[red * 3 + green * 5 + blue * 7 & 63] = before;
                }
                pixels[at++] = before;
              }
            }
            context.putImageData(image, 0, 0, left, top, columns, rows);
          }
        }

        function receive(event) {
          const data = new Uint8Array(event.data);
          switch (data[0]) {
            case 1:
              width = data[1] | data[2] << 8;
              height = data[3] | data[4] << 8;
              canvas.width = width;
              canvas.height = height;
              image = context.createImageData(width, height);
              pixels = new Uint32Array(image.data.buffer);
              pixels.fill(black);
              context.putImageData(image, 0, 0);
              if (data[5] === 1) forceViewOnly();
              tries = 0;
              place(true);
              note.hidden = true;
              keys.focus({ preventScroll: true });
              break;
            case 2: unpack(data, 1); break;
            case 3: unpack(data, 1); send([5]); break;
            case 4: canvas.style.cursor = new TextDecoder().decode(data.subarray(1)); break;
            case 5: copied = new TextDecoder().decode(data.subarray(1)); writeClipboard(); break;
            case 6: hasEnded = true; canvas.width = 0; tell(note.dataset['end' + data[1]], data[1]); break;
          }
        }

        // The connection.
        const send = bytes => { if (socket && socket.readyState === 1) socket.send(new Uint8Array(bytes)); };

        function connect() {
          hasEnded = false;
          socket = new WebSocket(location.origin.replace('http', 'ws') + '/screen');
          socket.binaryType = 'arraybuffer';
          socket.onmessage = receive;
          socket.onclose = async () => {
            socket = null;
            if (hasEnded) return;
            tell(note.dataset.lost);
            await new Promise(done => setTimeout(done, Math.min(8000, 700 * 2 ** tries++)));
            try { if ((await fetch('/alive', { cache: 'no-store' })).status === 401) { location.reload(); return; } } catch { }
            connect();
          };
        }

        function tell(text, reason) {
          note.firstElementChild.textContent = text;
          again.hidden = !reason;
          note.hidden = false;
          if (reason) again.focus();
        }

        // After "Disconnect" or a long silence the server wants the password again.
        again.onclick = () => location.reload();
        get('leave').onsubmit = () => { hasEnded = true; if (socket) socket.close(); };

        // The place of the picture: it fits into the window, and two fingers enlarge it.
        let fit = 1, zoom = 1, moveX = 0, moveY = 0;

        function place(isNew) {
          if (!width) return;
          fit = Math.min(stage.clientWidth / width, stage.clientHeight / height);
          if (isNew) zoom = 1;
          const scale = fit * zoom, freeX = stage.clientWidth - width * scale, freeY = stage.clientHeight - height * scale;
          moveX = freeX >= 0 ? freeX / 2 : Math.min(0, Math.max(freeX, moveX));
          moveY = freeY >= 0 ? freeY / 2 : Math.min(0, Math.max(freeY, moveY));
          canvas.style.transform = `translate(${moveX}px, ${moveY}px) scale(${scale})`;
          canvas.style.imageRendering = scale * devicePixelRatio >= 2 ? 'pixelated' : 'auto';
        }

        new ResizeObserver(() => place(false)).observe(stage);

        // The mouse. Its picture is drawn by this browser, so it never lags behind.
        let x = 0, y = 0, buttons = 0, modifiers = 0, isMoving = false;

        function sendMouse() {
          isMoving = false;
          if (!isViewOnly) send([1, x & 255, x >> 8, y & 255, y >> 8, buttons, modifiers]);
        }

        function moveTo(clientX, clientY) {
          const area = stage.getBoundingClientRect(), scale = fit * zoom;
          x = Math.max(0, Math.min(width - 1, Math.floor((clientX - area.left - moveX) / scale)));
          y = Math.max(0, Math.min(height - 1, Math.floor((clientY - area.top - moveY) / scale)));
        }

        const readModifiers = event => (event.shiftKey ? 1 : 0) | (event.ctrlKey || isMac && event.metaKey ? 2 : 0) | (event.altKey ? 4 : 0);

        function onMouse(event) {
          if (event.pointerType === 'touch') { onTouch(event); return; }
          event.preventDefault();
          moveTo(event.clientX, event.clientY);
          modifiers = readModifiers(event);
          if (event.type === 'pointerdown') { stage.setPointerCapture(event.pointerId); keys.focus({ preventScroll: true }); writeClipboard(); }
          if (event.buttons !== buttons) { buttons = event.buttons & 7; sendMouse(); }
          else if (!isMoving) { isMoving = true; requestAnimationFrame(sendMouse); }
        }

        for (const type of ['pointerdown', 'pointermove', 'pointerup', 'pointercancel']) stage.addEventListener(type, onMouse);
        stage.addEventListener('contextmenu', event => event.preventDefault());

        let turned = 0;
        function turn(distance) {
          turned += distance;
          const lines = Math.trunc(turned);
          if (lines && !isViewOnly) send([2, Math.max(-100, Math.min(100, lines)) & 255, modifiers]);
          turned -= lines;
        }

        stage.addEventListener('wheel', event => {
          event.preventDefault();
          modifiers = readModifiers(event);
          turn(-event.deltaY / (event.deltaMode === 1 ? 3 : event.deltaMode === 2 ? 1 : 100));
        }, { passive: false });

        // Fingers: a tap clicks, one finger drags, a long touch is the right button, two fingers scroll or enlarge.
        const fingers = new Map();
        let start = null, isDragging = false, waiting = 0, pair = null;

        function onTouch(event) {
          event.preventDefault();
          const finger = { x: event.clientX, y: event.clientY };
          if (event.type === 'pointerdown') {
            stage.setPointerCapture(event.pointerId);
            fingers.set(event.pointerId, finger);
            writeClipboard();
            if (fingers.size === 1) {
              start = finger;
              isDragging = false;
              waiting = setTimeout(() => { waiting = 0; start = null; click(finger, 2); if (navigator.vibrate) navigator.vibrate(15); }, 550);
            } else if (fingers.size === 2) {
              stopWaiting();
              release();
              start = null;
              const [a, b] = fingers.values();
              pair = { kind: '', x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, far: Math.hypot(a.x - b.x, a.y - b.y) };
              moveTo(pair.x, pair.y);
              sendMouse();
            }
            return;
          }
          if (event.type === 'pointermove') {
            if (!fingers.has(event.pointerId)) return;
            fingers.set(event.pointerId, finger);
            if (pair && fingers.size === 2) { movePair(); return; }
            if (!start) return;
            if (!isDragging && Math.hypot(finger.x - start.x, finger.y - start.y) > 9) {
              stopWaiting();
              isDragging = true;
              moveTo(start.x, start.y);
              sendMouse();
              buttons = 1;
              sendMouse();
            }
            if (isDragging) { moveTo(finger.x, finger.y); if (!isMoving) { isMoving = true; requestAnimationFrame(sendMouse); } }
            return;
          }
          fingers.delete(event.pointerId);
          if (fingers.size === 0) pair = null;
          if (start && !isDragging && waiting && event.type === 'pointerup') click(start, 1);
          stopWaiting();
          release();
          start = null;
        }

        const stopWaiting = () => { clearTimeout(waiting); waiting = 0; };
        const release = () => { if (buttons) { buttons = 0; sendMouse(); } };

        function click(finger, button) {
          moveTo(finger.x, finger.y);
          sendMouse();
          buttons = button;
          sendMouse();
          buttons = 0;
          sendMouse();
        }

        function movePair() {
          const [a, b] = fingers.values();
          const now = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2, far: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)) };
          if (!pair.kind) {
            if (Math.abs(now.far - pair.far) > 22) pair.kind = 'zoom';
            else if (Math.hypot(now.x - pair.x, now.y - pair.y) > 14) pair.kind = 'scroll';
            else return;
          }
          if (pair.kind === 'scroll') turn((now.y - pair.y) / 40);
          else {
            const area = stage.getBoundingClientRect(), before = zoom;
            zoom = Math.max(1, Math.min(6, zoom * now.far / pair.far));
            moveX = now.x - area.left - (pair.x - area.left - moveX) * zoom / before;
            moveY = now.y - area.top - (pair.y - area.top - moveY) * zoom / before;
            place(false);
          }
          Object.assign(pair, now);
        }

        // The keyboard. The field cannot be seen; it gets what a phone, another alphabet or the clipboard types.
        const encoder = new TextEncoder();
        function press(code, text = '', held = modifiers) {
          if (!isViewOnly) send([3, held, code.length, ...encoder.encode(code), ...encoder.encode(text)]);
        }

        const isModifier = key => key === 'Shift' || key === 'Control' || key === 'Alt' || key === 'AltGraph' || isMac && key === 'Meta';

        keys.addEventListener('keydown', event => {
          modifiers = readModifiers(event);
          if (event.isComposing || event.key === 'Process' || event.key === 'Dead' || event.key === 'Unidentified') return;
          if (event.key === 'F11' || event.key === 'F12') return;
          if (isModifier(event.key)) { event.preventDefault(); sendMouse(); return; }
          if (modifiers === 2 && event.code === 'KeyV') return; // comes as "paste"
          event.preventDefault();
          const text = [...event.key].length === 1 ? event.key : '';
          press(event.code || 'Unidentified', text, text && event.getModifierState('AltGraph') ? modifiers & 1 : modifiers);
        });

        keys.addEventListener('keyup', event => {
          if (isModifier(event.key)) { event.preventDefault(); modifiers = readModifiers(event); sendMouse(); }
        });

        // Something always stands in the field, or a phone would not report that something was deleted.
        const filler = '\u200b\u200b';
        let typed = filler;
        const clean = () => { keys.value = typed = filler; keys.setSelectionRange(filler.length, filler.length); };
        keys.addEventListener('input', event => {
          const now = keys.value;
          let same = 0;
          while (same < now.length && same < typed.length && now[same] === typed[same]) same++;
          for (let i = same; i < typed.length; i++) press('Backspace', '', 0);
          for (const letter of now.slice(same)) letter === '\n' ? press('Enter', '', 0) : press('Unidentified', letter, 0);
          typed = now;
          if (!event.isComposing || !now) clean();
        });
        clean();

        // The clipboard, in both directions.
        let copied = null;
        keys.addEventListener('paste', event => {
          event.preventDefault();
          const text = event.clipboardData.getData('text/plain');
          if (!text || isViewOnly) return;
          send([4, ...encoder.encode(text.slice(0, 200000))]);
          press('KeyV', '', 2);
        });

        /** Browsers allow it only shortly after a click or a key, so it is tried again with the next one. */
        async function writeClipboard() {
          if (copied === null || !navigator.clipboard) return;
          const text = copied;
          try { await navigator.clipboard.writeText(text); if (copied === text) copied = null; } catch { }
        }

        addEventListener('blur', () => { modifiers = 0; buttons = 0; sendMouse(); });

        // The buttons of the page.
        const look = get('look'), full = get('full');
        const showLook = () => look.setAttribute('aria-pressed', isViewOnly);
        look.onclick = () => { isViewOnly = !isViewOnly; showLook(); keys.focus({ preventScroll: true }); };
        function forceViewOnly() {
          isViewOnly = true;
          showLook();
          look.disabled = true;
          look.title = look.dataset.forced;
        }

        get('menu').onclick = () => { press('MetaLeft', '', 0); keys.focus({ preventScroll: true }); };
        get('keyboard').onclick = () => { keys.blur(); keys.focus({ preventScroll: true }); };
        full.hidden = !document.documentElement.requestFullscreen;
        full.onclick = async () => {
          await document.documentElement.requestFullscreen();
          // With this also Alt+Tab and the key of the menu belong to the desktop, where the browser can do it.
          if (navigator.keyboard && navigator.keyboard.lock) navigator.keyboard.lock().catch(() => { });
          keys.focus({ preventScroll: true });
        };

        connect();
        """;

    public static string Create(StatusTexts common, string userName)
    {
        DesktopTexts texts = DesktopTexts.For(common);
        string ends = string.Concat(texts.Ends.Select((text, index) => $" data-end{index + 1}=\"{Escape(text)}\""));
        return $"""
            <!DOCTYPE html>
            <html lang="{common.Language}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1, interactive-widget=overlays-content">
            <title>{ProductInfo.Name}</title><link rel="icon" href="/sail.svg"><link rel="stylesheet" href="/style.css"><link rel="stylesheet" href="/desktop.css"></head>
            <body><header id="bar"><img src="/sail.svg" alt=""><h1>{ProductInfo.Name}</h1><span id="user">{Escape(userName)}</span>
            {CreateButton("menu", texts.Menu, "M4 6h16M4 12h16M4 18h16")}
            {CreateButton("keyboard", texts.Keyboard, "M3 6h18v12H3zM7 10h.01M11 10h.01M15 10h.01M7 14h10")}
            {CreateButton("look", texts.ViewOnly, "M2 12c3-5 6-7 10-7s7 2 10 7c-3 5-6 7-10 7s-7-2-10-7zM12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z", $"aria-pressed=\"false\" data-forced=\"{Escape(texts.ViewOnlyForced)}\"")}
            {CreateButton("full", texts.FullScreen, "M4 9V4h5M20 9V4h-5M4 15v5h5M20 15v5h-5")}
            <form id="leave" method="post" action="/logout">{CreateButton("end", texts.Disconnect, "M12 3v9M6.5 7a8 8 0 1 0 11 0", isSubmit: true)}</form></header>
            <main id="stage"><canvas id="screen" role="img" aria-label="{Escape(texts.Screen)}"></canvas><textarea id="keys" aria-label="{Escape(texts.Screen)}" autocomplete="off" autocorrect="off" autocapitalize="none" spellcheck="false"></textarea>
            <div id="note" role="status" data-lost="{Escape(texts.Lost)}"{ends}><p>{Escape(texts.Connecting)}</p><button id="again" hidden>{Escape(texts.ConnectAgain)}</button></div></main>
            <script src="/desktop.js"></script></body></html>
            """;
    }

    private static string CreateButton(string id, string text, string picture, string more = "", bool isSubmit = false) =>
        $"<button id=\"{id}\" type=\"{(isSubmit ? "submit" : "button")}\" title=\"{Escape(text)}\" {more}><svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path d=\"{picture}\"/></svg><span>{Escape(text)}</span></button>";

    private static string Escape(string text) => WebUtility.HtmlEncode(text);
}
