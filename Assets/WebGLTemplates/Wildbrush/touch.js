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

  // What the adventure's buttons show and send (docs/adventure-touch.md). Without a page: touch.test.mjs.
  function adventureButtons(state) {
    var extras = [], tools = state.thumbs || [];
    if (state.fishing) extras.push(['Stop', 'press Escape'], ['Put back', 'press F']);
    else if (state.boat === 'Draw in') extras.push(['Stop', 'press Escape']);
    else if (state.rod) extras.push(['Bait', 'press B']);
    if (state.seeds) extras.push(['Other seed', 'wheel']);
    var held = tools.filter(function (t) { return t.held; })[0];
    return {
      use: state.act || (state.fishing ? 'Draw in' : ''),
      boat: state.boat || '', // the rod's button in a boat, where the use button gets one out
      extras: extras,
      tools: tools.map(function (t) { return { name: t.name, held: t.held, say: 'press ' + t.key }; }),
      held: tools.length ? (held ? held.name : 'Tools') : '',
      books: [['Bag', 'press I'], ['Map', 'map'], ['Book', 'press L'], ['Plans', 'press U']]
    };
  }

  if (typeof module !== 'undefined' && module.exports) module.exports = { painter: painter, stick: stick, isTap: isTap, forStick: forStick, adventureButtons: adventureButtons };
  if (!root.document) return;

  // ---- the page ----

  var ICONS = {
    hills: 'M2.500 19c2-5.500 4-8.500 7-8.500 2.500 0 3.500 2.500 4.500 4.500 1-1 2-2 3.500-2 2 0 3 3 4 6z',
    water: 'M3 8c3-2.500 5 2.500 8.500 0s6 2.500 9.500 0M3 13c3-2.500 5 2.500 8.500 0s6 2.500 9.500 0M3 18c3-2.500 5 2.500 8.500 0s6 2.500 9.500 0',
    tree: 'M12 3l-4 6h2l-4 5h2.500L5 18h14l-3.500-4H18l-4-5h2zM12 18v3.500',
    flower: 'M10.2 8.5a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0M12 6.700c-2-4-5 0-1.700 1.300-4.300.7-1.800 4.700.8 2 0 4.300 4 3 2.500-.2 4 1.600 3.500-3.100-.1-2.300 2.500-3.500-1.500-5-1.500-.8zM12 12v9M12 18c2-3 4-3 5.500-2.700',
    stones: 'M3 19c0-5 2.500-9 7-9 4 0 5 3 6 4.500 2.500 0 5 1.500 5 4.500z',
    cabin: 'M3.500 12 12 4.500l8.500 7.500M6 10v9.500h12V10M10.500 19.500V15h3v4.500',
    erase: 'M4 15l9-9.500 7 6L12.500 20H8zM9 10.500l7 6',
    more: 'M5 12h.1M12 12h.1M19 12h.1',
    menu: 'M4 7h16M4 12h11M4 17h16',
    map: 'M4 6l5-2 6 2.500 5-2v13.500l-5 2L9 17.500l-5 2zM9 4v13.500M15 6.500V20',
    undo: 'M8 5 4 9l4 4M4 9h9a6 5 0 0 1 0 10H9',
    up: 'M12 19V6M6.500 11 12 5.500 17.500 11',
    down: 'M12 4v15M5 12l7 7 7-7',
    close: 'M6 6l12 12M18 6 6 18',
    sun: 'M8.4 13a3.6 3.6 0 1 0 7.2 0a3.6 3.6 0 1 0 -7.2 0M12 5.500V7M5.800 8.300l1.100 1M18.200 8.300l-1.100 1M3.500 15H5M19 15h1.500M3 19.500h18',
    moon: 'M15 3.500A9 9 0 1 0 20.500 16 7.500 7.500 0 0 1 15 3.500z'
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
        if (up) up(e, e.type !== 'pointerup');
      };
      // A button that is taken away under the finger lets go as well.
      b.addEventListener('lostpointercapture', lift);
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
    // In an adventure the button is E itself, held as long as the finger is: warm hands, reel, draw a cast.
    var holdingE = false;
    function letGoE() {
      if (!holdingE) return;
      holdingE = false;
      say('key E 0');
    }
    var use = button('round use', null, '', function () {
      if (!state.adventure) return;
      holdingE = true;
      say('key E 1');
    }, function (e, cancelled) {
      if (holdingE) letGoE();
      else if (!cancelled && !state.adventure) say('use');
    }, 'use');
    // In a boat with the rod: held like the left mouse button, by a key no computer part reads.
    var holdingRod = false;
    function letGoRod() {
      if (!holdingRod) return;
      holdingRod = false;
      say('key F8 0');
    }
    var boat = button('round use boat', null, '', function () {
      holdingRod = true;
      say('key F8 1');
    }, letGoRod, 'rod');
    var moveWord = make('p', 'word move', 'Move'), lookWord = make('p', 'word look', 'Drag to look'), jumpWord = make('p', 'word jumping', 'Jump');
    var walking = group('walking', [base, use, boat, jump, sink, land, moveWord, lookWord, jumpWord]);

    // The adventure's own.
    var creeping = false;
    function creep(on) {
      if (on === creeping) return;
      creeping = on;
      say('key C ' + (on ? 1 : 0));
      say('sink ' + (on ? 1 : 0)); // half as fast is the walker's own business
      creepButton.classList.toggle('on', on);
    }
    var creepButton = tap('pill creep', null, 'Creep', function () { creep(!creeping); });
    var toolButton = tap('pill held-tool', null, 'Tools', function () {
      bookSheet.hidden = true;
      strip.hidden = !strip.hidden;
    }, 'tools');
    var bookButton = tap('round small books', 'more', null, function () {
      strip.hidden = true;
      bookSheet.hidden = !bookSheet.hidden;
    }, 'bag, map, book and plans');
    var extraRow = make('div', 'extras'), strip = make('div', 'sheet strip'), bookSheet = make('div', 'sheet books-list');
    strip.hidden = bookSheet.hidden = true;
    [creepButton, toolButton, bookButton, extraRow, strip, bookSheet].forEach(function (part) { walking.appendChild(part); });
    var drawnExtras = '', drawnTools = '';
    // Rebuilt only when it changes, so that a button is not taken from under a finger.
    function fill(box, list, act) {
      box.textContent = '';
      list.forEach(function (one) { box.appendChild(act(one)); });
    }
    function showAdventure(buttons) {
      var extras = JSON.stringify(buttons.extras), tools = JSON.stringify(buttons.tools);
      if (extras !== drawnExtras) {
        drawnExtras = extras;
        fill(extraRow, buttons.extras, function (one) { return tap('pill', null, one[0], function () { say(one[1]); }); });
      }
      if (tools !== drawnTools) {
        drawnTools = tools;
        fill(strip, buttons.tools, function (tool) {
          return tap('item' + (tool.held ? ' on' : ''), null, tool.name, function () {
            strip.hidden = true;
            say(tool.say);
          });
        });
      }
      toolButton.lastChild.textContent = buttons.held;
      if (!bookSheet.childNodes.length) fill(bookSheet, buttons.books, function (one) {
        return tap('item', null, one[0], function () {
          bookSheet.hidden = true;
          say(one[1]);
        });
      });
    }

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
    var explore = tap('pill explore', null, 'Step inside', function () { say('explore'); });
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
      strip.hidden = bookSheet.hidden = true;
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
      if (state.adventure) entry('Adventure menu', function () { say('press Escape'); });
      else if (!state.visiting) entry('Share', function () { act.share(); });
      else entry('Make it mine', function () { act.mine(); });
      if (state.mode === 'walk' && !state.visiting && !state.adventure) entry('Back to painting', function () { say('paint'); });
      if (state.mode === 'paint' && state.mayAdventure) entry('Adventure', function () { say('adventure'); });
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
        letGoE();
        letGoRod();
        creep(false);
        looking = null;
        drawnMode = mode;
        if (writing && mode !== 'page') writing.shut();
      }
      walking.hidden = mode !== 'walk';
      painting.hidden = mode !== 'paint';
      menuButton.hidden = mode !== 'walk' && mode !== 'paint';
      mapButton.hidden = mode !== 'walk' && mode !== 'paint';
      closeButton.hidden = mode !== 'page' || !!state.standing; // the title is not closed
      write.hidden = mode !== 'page' || !state.field;
      // A page with a line of its own says where it is: the box lies on it.
      write.style.top = state.line ? 'calc(' + state.line * 100 + 'vh - 22px)' : '';
      write.lastChild.textContent = state.line ? state.value || state.field + '…'
        : state.field + (state.value ? ': ' + state.value : '…');
      var buttons = state.adventure ? adventureButtons(state) : null;
      var words = buttons ? buttons.use : state.use || '';
      use.hidden = !words && !holdingE;
      if (words) use.lastChild.textContent = words;
      var rodWords = buttons ? buttons.boat : '';
      boat.hidden = !rodWords && !holdingRod;
      if (rodWords) boat.lastChild.textContent = rodWords;
      if (rodWords) creep(false);
      if (buttons) showAdventure(buttons);
      creepButton.hidden = bookButton.hidden = extraRow.hidden = !buttons;
      if (rodWords) creepButton.hidden = true; // the rod's button stands there, and there is nothing to creep in
      toolButton.hidden = !buttons || !buttons.held;
      if (!buttons) strip.hidden = bookSheet.hidden = true;
      sink.hidden = !state.fly;
      land.hidden = !state.fly;
      // Walking, the picture is left clear: unseen, the menu and the map let the finger through; jump still jumps.
      var seen = mode !== 'walk' || !!state.shown || !menu.hidden;
      skyButton.hidden = menuButton.hidden || !!state.adventure; // no setting of time or season there
      skyButton.classList.toggle('walk', mode === 'walk');
      skyButton.querySelector('path').setAttribute('d', ICONS[state.night ? 'moon' : 'sun']);
      if (buttons) mapButton.hidden = true; // the map is in the list with the bag and the book
      [menuButton, mapButton, skyButton, land].forEach(function (b) { b.classList.toggle('unseen', !seen); });
      bookButton.classList.toggle('unseen', !seen && bookSheet.hidden);
      toolButton.classList.toggle('unseen', !seen && strip.hidden);
      creepButton.classList.toggle('unseen', !seen && !creeping);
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
