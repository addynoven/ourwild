// Playing with fingers: the buttons over the game and the reading of the gestures. The game is told in
// short lines (StudioScreen.Touch.cs) and tells back what to show. A computer with a mouse never sees
// any of this until a finger touches its screen.
(function (root) {
  'use strict';

  // ---- gestures, without a page (tools/browser/touch.test.mjs) ----

  var WAIT = 110, SLIP = 9; // milliseconds and pixels before a single finger is a brush

  // One finger paints, two move, turn and zoom. The brush waits a moment, so that two fingers coming
  // down one after the other leave no dab. out(word, numbers); x and y are pixels.
  function painter(out) {
    var fingers = new Map(), first = null, painting = false, two = false, last = null;

    function pair() {
      var p = Array.from(fingers.values()).slice(0, 2);
      return { x: (p[0].x + p[1].x) / 2, y: (p[0].y + p[1].y) / 2,
        far: Math.hypot(p[1].x - p[0].x, p[1].y - p[0].y), turn: Math.atan2(p[1].y - p[0].y, p[1].x - p[0].x) };
    }
    function start() {
      painting = true;
      var p = fingers.get(first.id) || first; // gone already when a tap starts it
      out('down', [first.x, first.y]);
      if (p.x !== first.x || p.y !== first.y) out('drag', [p.x, p.y]);
    }
    return {
      down: function (id, x, y, now) {
        fingers.set(id, { x: x, y: y });
        if (fingers.size === 1) { first = { id: id, x: x, y: y, at: now }; two = false; return; }
        if (painting) { var p = fingers.get(first.id); out('up', [p.x, p.y]); painting = false; }
        two = true;
        first = null;
        last = pair();
      },
      move: function (id, x, y, now) {
        var p = fingers.get(id);
        if (!p) return;
        p.x = x;
        p.y = y;
        if (two) {
          if (fingers.size < 2) return;
          var next = pair(), turn = next.turn - last.turn;
          turn = Math.atan2(Math.sin(turn), Math.cos(turn));
          out('pinch', [next.x - last.x, next.y - last.y, last.far > 0 ? next.far / last.far : 1, turn * 180 / Math.PI]);
          last = next;
        } else if (painting) out('drag', [x, y]);
        else if (first && (now - first.at >= WAIT || Math.hypot(x - first.x, y - first.y) > SLIP)) start();
      },
      // A finger held still paints too.
      tick: function (now) { if (first && !painting && !two && now - first.at >= WAIT * 2) start(); },
      up: function (id, x, y, cancelled) {
        if (!fingers.delete(id)) return;
        if (two) {
          if (fingers.size === 0) two = false;
          else if (fingers.size >= 2) last = pair();
          return;
        }
        if (cancelled && !painting) { first = null; return; }
        if (first && !painting) start(); // a tap is a dab
        if (painting) out('up', [x, y]);
        painting = false;
        first = null;
      }
    };
  }

  // The stick: where the thumb is from where the stick lies. Far out runs.
  function stick(dx, dy, reach) {
    var far = Math.hypot(dx, dy) / reach;
    if (far < .18) return { x: 0, y: 0, run: 0, knobX: dx, knobY: dy };
    var k = far > 1 ? 1 / far : 1;
    return { x: dx * k / reach, y: -dy * k / reach, run: far > .95 ? 1 : 0, knobX: dx * k, knobY: dy * k };
  }

  // A short touch that stays put (Coach.IsTap in the game says the same).
  function isTap(ms, far) { return ms < 300 && far < 10; }

  // The left lower part of the screen, where a thumb becomes the stick.
  function forStick(x, y, wide, high) { return x < wide * .45 && y > high * .35; }

  if (typeof module !== 'undefined' && module.exports) module.exports = { painter: painter, stick: stick, isTap: isTap, forStick: forStick };
  if (!root.document) return;

  // ---- the page ----

  var ICONS = {
    hills: 'M3 19l6-11 4 6 3-4 5 9z',
    water: 'M3 8c3-3 5 3 9 0s6 3 9 0M3 15c3-3 5 3 9 0s6 3 9 0',
    tree: 'M12 3l6 9h-3l4 6H5l4-6H6zM12 18v3',
    flower: 'M12 12v9M12 12a3 3 0 100-6 3 3 0 000 6zM12 18c3 0 4-2 4-3',
    stones: 'M3 18l4-8 5 2 3-4 6 10z',
    cabin: 'M4 11l8-7 8 7v9H4zM10 20v-6h4v6',
    erase: 'M4 15l9-9 6 6-7 7H8zM9 10l6 6',
    more: 'M6 12h.1M12 12h.1M18 12h.1',
    menu: 'M4 7h16M4 12h16M4 17h16',
    map: 'M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2zM9 4v14M15 6v14',
    undo: 'M9 7L4 12l5 5M4 12h11a5 5 0 010 10h-2',
    up: 'M12 20V5M5 12l7-7 7 7',
    down: 'M12 4v15M5 12l7 7 7-7',
    close: 'M6 6l12 12M18 6L6 18',
    sun: 'M12 8a4 4 0 100 8 4 4 0 000-8zM12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.500 1.500M17.500 17.500L19 19M5 19l1.500-1.500M17.500 6.500L19 5',
    moon: 'M15 4a8.500 8.500 0 105 13 7 7 0 01-5-13z'
  };

  root.wildtouch = function (stage, canvas, phone, ratio) {
    var send = null, told = false, on = false, state = { mode: 'wait', tools: [] };
    var ui = make('div', 'touch');
    ui.hidden = true;
    stage.appendChild(ui);

    function make(tag, className, words) {
      var made = document.createElement(tag);
      if (className) made.className = className;
      if (words) made.textContent = words;
      return made;
    }
    function icon(name) {
      var svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
      svg.setAttribute('viewBox', '0 0 24 24');
      var path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
      path.setAttribute('d', ICONS[name] || ICONS.more);
      svg.appendChild(path);
      return svg;
    }
    function say(line) { if (send) send(line); }

    // A button answers the finger that goes down on it, so that several work at once.
    function button(className, name, words, down, up, label) {
      var b = make('button', className);
      b.type = 'button';
      if (name) b.appendChild(icon(name));
      if (words !== null) b.appendChild(make('span', '', words));
      b.setAttribute('aria-label', label || words || name);
      var held = null;
      b.addEventListener('pointerdown', function (e) {
        if (held !== null) return;
        held = e.pointerId;
        b.setPointerCapture(e.pointerId);
        b.classList.add('held');
        if (down) down(e);
      });
      var lift = function (e) {
        if (e.pointerId !== held) return;
        held = null;
        b.classList.remove('held');
        if (up) up(e, e.type === 'pointercancel');
      };
      b.addEventListener('pointerup', lift);
      b.addEventListener('pointercancel', lift);
      return b;
    }
    // Pressed when the finger lifts, for what opens something.
    function tap(className, name, words, act, label) {
      return button(className, name, words, null, function (e, cancelled) { if (!cancelled) act(); }, label);
    }

    // The picture itself: looking round, painting, or the pointer of the game's own pages.
    var pad = make('div', 'pad');
    ui.appendChild(pad);
    var share = function (e) {
      var r = pad.getBoundingClientRect();
      return [(e.clientX - r.left) / r.width, (e.clientY - r.top) / r.height];
    };
    var brush = painter(function (word, n) {
      var r = pad.getBoundingClientRect();
      if (word === 'pinch') say('pinch ' + (n[0] / r.width) + ' ' + (n[1] / r.height) + ' ' + n[2] + ' ' + n[3]);
      else say(word + ' ' + ((n[0] - r.left) / r.width) + ' ' + ((n[1] - r.top) / r.height));
    });
    var looking = null, pointing = null, taps = new Map();
    pad.addEventListener('pointerdown', function (e) {
      pad.setPointerCapture(e.pointerId);
      var open = !menu.hidden;
      closeSheets();
      if (open) show();
      if (state.mode === 'sky') taps.set(e.pointerId, { x: e.clientX, y: e.clientY, at: e.timeStamp });
      else if (state.mode === 'paint') brush.down(e.pointerId, e.clientX, e.clientY, e.timeStamp);
      else if (state.mode === 'walk') {
        if (open) return;
        taps.set(e.pointerId, { x: e.clientX, y: e.clientY, at: e.timeStamp });
        var r = pad.getBoundingClientRect();
        if (thumb === null && forStick(e.clientX - r.left, e.clientY - r.top, r.width, r.height)) land_(e);
        else if (looking === null) looking = { id: e.pointerId, x: e.clientX, y: e.clientY };
      } else if (state.mode === 'page' && pointing === null) {
        pointing = e.pointerId;
        say('down ' + share(e).join(' '));
      }
    });
    pad.addEventListener('pointermove', function (e) {
      if (looking && e.pointerId === looking.id) {
        say('look ' + (e.clientX - looking.x) + ' ' + (e.clientY - looking.y));
        looking.x = e.clientX;
        looking.y = e.clientY;
      } else if (e.pointerId === thumb) push(e);
      else if (e.pointerId === pointing) say('drag ' + share(e).join(' '));
      else brush.move(e.pointerId, e.clientX, e.clientY, e.timeStamp);
    });
    var lifted = function (e) {
      if (looking && e.pointerId === looking.id) looking = null;
      if (e.pointerId === thumb) rest();
      var from = taps.get(e.pointerId);
      taps.delete(e.pointerId);
      // On the Sky panel a slow press counts as well.
      if (from && e.type !== 'pointercancel' && isTap(state.mode === 'sky' ? 0 : e.timeStamp - from.at, Math.hypot(e.clientX - from.x, e.clientY - from.y)))
        say('tap ' + share(e).join(' '));
      if (e.pointerId === pointing) {
        pointing = null;
        say('up ' + share(e).join(' '));
      }
      brush.up(e.pointerId, e.clientX, e.clientY, e.type === 'pointercancel');
    };
    pad.addEventListener('pointerup', lifted);
    pad.addEventListener('pointercancel', lifted);
    setInterval(function () { brush.tick(performance.now()); }, 60);

    // Everything else stands inside the safe part of the screen.
    var safe = make('div', 'safe');
    ui.appendChild(safe);
    function group(className, children) {
      var g = make('div', 'group ' + className);
      children.forEach(function (c) { g.appendChild(c); });
      safe.appendChild(g);
      return g;
    }

    // Walking.
    var base = make('div', 'stick'), knob = make('i');
    base.appendChild(knob);
    var thumb = null;
    // The stick lies where the thumb came down, and is gone when it lifts.
    function land_(e) {
      thumb = e.pointerId;
      var r = safe.getBoundingClientRect();
      base.style.left = (e.clientX - r.left - 64) + 'px';
      base.style.top = (e.clientY - r.top - 64) + 'px';
      base.style.bottom = 'auto';
      base.classList.add('held');
      push(e);
    }
    function push(e) {
      var r = base.getBoundingClientRect();
      var s = stick(e.clientX - r.left - r.width / 2, e.clientY - r.top - r.height / 2, r.width / 2);
      knob.style.transform = 'translate(' + s.knobX + 'px,' + s.knobY + 'px)';
      base.classList.toggle('running', !!s.run);
      say('move ' + s.x + ' ' + s.y + ' ' + s.run);
    }
    function rest() {
      thumb = null;
      knob.style.transform = '';
      base.style.left = base.style.top = base.style.bottom = '';
      base.classList.remove('running', 'held');
      say('move 0 0 0');
    }
    var jump = button('round jump', 'up', null, function () { say('jump 1'); }, function () { say('jump 0'); }, 'jump');
    var sink = button('round sink', 'down', null, function () { say('sink 1'); }, function () { say('sink 0'); }, 'fly down');
    var land = tap('pill land', null, 'Land', function () { say('land'); });
    var use = tap('round use', null, '', function () { say('use'); }, 'use');
    var moveWord = make('p', 'word move', 'Move'), lookWord = make('p', 'word look', 'Drag to look'), jumpWord = make('p', 'word jumping', 'Jump');
    var walking = group('walking', [base, use, jump, sink, land, moveWord, lookWord, jumpWord]);

    // Painting.
    var undo = tap('round small undo', 'undo', null, function () { say('undo'); }, 'undo');
    var size = make('div', 'size'), knobSize = make('i');
    size.appendChild(knobSize);
    size.setAttribute('aria-label', 'brush size');
    var sizing = null;
    function resize(e) {
      var r = size.getBoundingClientRect();
      var v = Math.min(1, Math.max(0, (r.bottom - e.clientY) / r.height));
      knobSize.style.bottom = (v * 100) + '%';
      say('size ' + v);
    }
    size.addEventListener('pointerdown', function (e) { sizing = e.pointerId; size.setPointerCapture(e.pointerId); resize(e); });
    size.addEventListener('pointermove', function (e) { if (e.pointerId === sizing) resize(e); });
    size.addEventListener('pointerup', function () { sizing = null; });
    size.addEventListener('pointercancel', function () { sizing = null; });
    var row = make('div', 'row');
    var explore = tap('pill explore', null, 'Explore', function () { say('explore'); });
    var painting = group('painting', [undo, size, row, explore]);
    var more = make('div', 'sheet more');
    more.hidden = true;
    safe.appendChild(more);

    // Both.
    var menuButton = tap('round small menu', 'menu', null, function () {
      more.hidden = true;
      menu.hidden = !menu.hidden;
    }, 'menu');
    var mapButton = tap('round small map', 'map', null, function () { say('map'); }, 'map');
    var skyButton = tap('round small sky', 'sun', null, function () {
      closeSheets();
      say('sky');
    }, 'sky');
    safe.appendChild(skyButton);
    var closeButton = tap('round small close', 'close', null, function () { say('close'); }, 'close');
    var menu = make('div', 'sheet list');
    menu.hidden = true;
    safe.appendChild(menuButton);
    safe.appendChild(mapButton);
    safe.appendChild(closeButton);
    safe.appendChild(menu);
    var note = make('p', 'note');
    safe.appendChild(note);

    // The line to write on: the phone's own keyboard comes up for a real input.
    var write = tap('pill write', null, '', openWriting);
    safe.appendChild(write);
    var writing = null;
    function openWriting() {
      if (writing) return;
      var input = make('input');
      input.type = 'text';
      input.maxLength = 120;
      input.value = state.value || '';
      input.placeholder = state.field;
      input.enterKeyHint = 'done';
      var form = make('form', 'writing'), ok = make('button', 'pill', 'OK');
      var cancel = make('button', 'pill', 'Cancel');
      cancel.type = 'button';
      form.appendChild(input);
      form.appendChild(ok);
      form.appendChild(cancel);
      function shut() {
        if (!writing) return;
        writing = null;
        form.remove();
        keys(1);
      }
      form.addEventListener('submit', function (e) {
        e.preventDefault();
        say('text ' + input.value);
        shut();
      });
      cancel.addEventListener('click', shut);
      writing = { shut: shut };
      keys(0);
      ui.appendChild(form);
      input.focus(); // within the tap, or a phone shows no keyboard
    }

    var keys = function () {}, act = {};

    function closeSheets() {
      menu.hidden = true;
      more.hidden = true;
    }

    function entry(words, run) {
      var b = tap('item', null, words, function () {
        closeSheets();
        run();
      });
      menu.appendChild(b);
      return b;
    }

    function fillMenu() {
      menu.textContent = '';
      entry(state.muted ? 'Sound on' : 'Sound off', function () { say('sound'); });
      entry('Photo', function () { act.photo(); });
      entry('Always show controls', function () { say('always'); }).classList.toggle('on', !!state.always);
      if (!state.visiting) entry('Share', function () { act.share(); });
      else entry('Make it mine', function () { act.mine(); });
      if (state.mode === 'walk' && !state.visiting) entry('Back to painting', function () { say('paint'); });
      if (state.mode === 'paint' && !state.visiting) entry('Brush maker', function () { say('brushes'); });
      if (stage.requestFullscreen) entry(document.fullscreenElement ? 'Leave full screen' : 'Full screen', function () { act.full(); });
    }

    var drawnRow = '';
    function fillRow() {
      var key = state.tool + ':' + state.tools.length;
      if (key === drawnRow) return;
      drawnRow = key;
      row.textContent = '';
      more.textContent = '';
      var chosenInMore = false;
      state.tools.forEach(function (tool, i) {
        var chosen = i === state.tool;
        var choose = function () { more.hidden = true; say('tool ' + i); };
        if (tool.main) {
          var b = tap('tool' + (chosen ? ' on' : ''), tool.icon, tool.name, choose);
          row.appendChild(b);
        } else {
          chosenInMore = chosenInMore || chosen;
          more.appendChild(tap('item' + (chosen ? ' on' : ''), null, tool.name, choose));
        }
      });
      row.appendChild(tap('tool' + (chosenInMore || state.tool < 0 ? ' on' : ''), 'more', 'More', function () {
        menu.hidden = true;
        more.hidden = !more.hidden;
      }));
    }

    var drawnMode = '';
    function show() {
      var mode = state.mode;
      ui.hidden = !on;
      if (mode !== drawnMode) {
        // What was held in one mode is let go in the next.
        closeSheets();
        if (thumb !== null) rest();
        looking = null;
        drawnMode = mode;
        if (writing && mode !== 'page') writing.shut();
      }
      walking.hidden = mode !== 'walk';
      painting.hidden = mode !== 'paint';
      menuButton.hidden = mode !== 'walk' && mode !== 'paint';
      mapButton.hidden = mode !== 'walk' && mode !== 'paint';
      closeButton.hidden = mode !== 'page';
      write.hidden = mode !== 'page' || !state.field;
      write.lastChild.textContent = state.field + (state.value ? ': ' + state.value : '…');
      use.hidden = !state.use;
      use.lastChild.textContent = state.use || '';
      sink.hidden = !state.fly;
      land.hidden = !state.fly;
      // Walking, the picture is left clear: unseen, the menu and the map let the finger through; jump still jumps.
      var seen = mode !== 'walk' || !!state.shown || !menu.hidden;
      skyButton.hidden = menuButton.hidden;
      skyButton.classList.toggle('walk', mode === 'walk');
      skyButton.querySelector('path').setAttribute('d', ICONS[state.night ? 'moon' : 'sun']);
      [menuButton, mapButton, skyButton, land].forEach(function (b) { b.classList.toggle('unseen', !seen); });
      [jump, sink].forEach(function (b) { b.classList.toggle('faded', !seen); });
      base.classList.toggle('teach', !!state.moveHint);
      base.classList.toggle('always', !!state.always);
      moveWord.classList.toggle('unseen', !state.moveHint);
      lookWord.classList.toggle('unseen', !state.lookHint);
      jumpWord.classList.toggle('unseen', !state.jumpHint);
      note.textContent = state.say || '';
      note.hidden = !state.say;
      fillRow();
      knobSize.style.bottom = (Math.min(1, Math.max(0, state.size || 0)) * 100) + '%';
      if (!menu.hidden) fillMenu();
    }
    menuButton.addEventListener('pointerup', function () { if (!menu.hidden) fillMenu(); });

    function turn(next) {
      if (!send) return;
      if (next === on && told) return;
      on = next;
      told = true;
      stage.classList.toggle('touching', on);
      say('on ' + (on ? 1 : 0) + ' ' + ratio + ' ' + (phone ? 1 : 0));
      show();
    }
    // A finger switches to these; a mouse, on a computer that has both, switches back.
    var finger = phone;
    root.addEventListener('pointerdown', function (e) {
      if (e.pointerType === 'touch') { finger = true; turn(true); }
      else if (e.pointerType === 'mouse' && !phone) { finger = false; turn(false); }
    }, true);

    return {
      // The game is there: from now on it can be told.
      game: function (to) {
        send = to;
        if (finger) turn(true);
      },
      state: function (next) {
        state = next;
        show();
      },
      // What the page itself does for the menu.
      page: function (actions) {
        act = actions;
        keys = actions.keys;
      },
      on: function () { return on; }
    };
  };
})(typeof window !== 'undefined' ? window : globalThis);
