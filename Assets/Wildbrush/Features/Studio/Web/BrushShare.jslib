// Brushes by link: all talk with the server for them is here, and the small box that shows a link.
// What the browser keeps: the keys of the brushes shared from here, so that they can be deleted.
// Names are only ever put on the page as text.
mergeInto(LibraryManager.library, {
  $WildBrush: {
    game: null,
    id: null,
    box: null,

    // The same address as the worlds' in index.html; a game served from this computer uses the local server.
    server: function () {
      return window.wildbrushShareServer || (/^(localhost|127\.0\.0\.1)$/.test(location.hostname)
        ? 'http://127.0.0.1:8787' : 'https://wildbrush-share.wildbrush-share.workers.dev');
    },

    ask: function (path, options) {
      var stop = new AbortController();
      var timer = setTimeout(function () { stop.abort(); }, 20000);
      options = options || {};
      options.signal = stop.signal;
      options.credentials = 'omit';
      return fetch(WildBrush.server() + path, options).then(function (response) {
        if (response.ok) return response.json();
        return response.json().catch(function () { return {}; }).then(function (body) {
          throw new Error(body.error || 'busy');
        });
      }, function () { throw new Error('network'); }).finally(function () { clearTimeout(timer); });
    },

    said: function (code) {
      return {
        network: 'No connection to the sharing server. Your brush is safe here; try again in a little while.',
        unknown: 'This brush isn\u2019t here. It may have been deleted, or the link is not whole.',
        hidden: 'This brush is hidden while someone takes a look at it.',
        'too-many': 'That is a lot of sharing. Please wait a while and try again.',
        broken: 'This brush could not be read by the server.'
      }[code] || 'Something went wrong. Please try again in a little while.';
    },

    stored: function () {
      try { return JSON.parse(localStorage.getItem('wildbrush.brushShares')) || []; }
      catch (e) { return []; }
    },

    store: function (list) {
      try { localStorage.setItem('wildbrush.brushShares', JSON.stringify(list)); return true; }
      catch (e) { return false; }
    },

    element: function (tag, props, children) {
      var made = document.createElement(tag);
      Object.keys(props || {}).forEach(function (key) { made[key] = props[key]; });
      (children || []).forEach(function (child) { made.appendChild(child); });
      return made;
    },

    button: function (words, act) {
      var made = WildBrush.element('button', { type: 'button', textContent: words });
      made.addEventListener('click', act);
      return made;
    },

    keys: function (game) {
      if (WildBrush.game) SendMessage(WildBrush.game, 'Keys', game);
    },

    close: function () {
      if (!WildBrush.box) return;
      WildBrush.box.remove();
      WildBrush.box = null;
      setTimeout(function () { WildBrush.keys(1); Module.canvas.focus(); }, 0);
    },

    // A box in the look of the page's other boxes (share.css).
    open: function (children) {
      WildBrush.close();
      var shade = WildBrush.element('div', { className: 'shade' },
        [WildBrush.element('div', { className: 'box' }, children)]);
      (Module.canvas.parentElement || document.body).appendChild(shade);
      WildBrush.box = shade;
      if (document.pointerLockElement) document.exitPointerLock();
      setTimeout(function () { WildBrush.keys(0); }, 0);
      return shade;
    },

    show: function (title, words, link) {
      var line = WildBrush.element('p', { className: 'said', textContent: words });
      var rows = [WildBrush.element('h2', { textContent: title }), line];
      if (link) {
        var field = WildBrush.element('input', { readOnly: true, value: link, id: 'brush-link' });
        field.addEventListener('focus', function () { field.select(); });
        rows.push(WildBrush.element('div', { className: 'row' }, [field, WildBrush.button('Copy', function () {
          navigator.clipboard.writeText(link).then(function () { line.textContent = 'Copied.'; },
            function () { line.textContent = 'Could not copy. Mark the link and copy it by hand.'; });
        })]));
      }
      var shared = WildBrush.stored();
      if (shared.length) {
        rows.push(WildBrush.element('h3', { textContent: 'Brushes shared from this browser' }));
        rows.push(WildBrush.element('ul', {}, shared.map(function (one) {
          return WildBrush.element('li', {}, [
            WildBrush.element('span', { textContent: one.name }),
            WildBrush.button('Delete', function () {
              if (!confirm('Delete this shared brush? Its link will stop working. Your own brush stays.')) return;
              var forget = function () {
                WildBrush.store(WildBrush.stored().filter(function (s) { return s.id !== one.id; }));
                WildBrush.show(title, 'Deleted.', null);
              };
              WildBrush.ask('/api/brushes/' + one.id, { method: 'DELETE', headers: { Authorization: 'Bearer ' + one.key } })
                .then(forget, function (error) {
                  if (error.message === 'unknown') forget();
                  else line.textContent = WildBrush.said(error.message);
                });
            })
          ]);
        })));
      }
      rows.push(WildBrush.element('div', { className: 'row' }, [WildBrush.button('Close', WildBrush.close)]));
      WildBrush.open(rows);
    }
  },

  WildBrushLink__deps: ['$WildBrush'],
  WildBrushLink: function (receiver) {
    WildBrush.game = UTF8ToString(receiver);
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') WildBrush.close(); });
    var id = new URLSearchParams(location.search).get('b');
    if (id === null) return;
    if (!/^[0-9A-Za-z]{10}$/.test(id)) {
      setTimeout(function () { WildBrush.show('A shared brush', WildBrush.said('unknown'), null); }, 0);
      return;
    }
    WildBrush.ask('/api/brushes/' + id).then(function (found) {
      WildBrush.id = id;
      SendMessage(WildBrush.game, 'Visit', found.recipe);
    }).catch(function (error) {
      WildBrush.show('A shared brush', WildBrush.said(error.message), null);
    });
  },

  WildBrushShare__deps: ['$WildBrush'],
  WildBrushShare: function (recipe, name) {
    var text = UTF8ToString(recipe), called = UTF8ToString(name);
    setTimeout(function () {
      WildBrush.show('Share your brush', 'Sending your brush\u2026', null);
      WildBrush.ask('/api/brushes', { method: 'POST', body: text }).then(function (made) {
        var held = WildBrush.store([{ id: made.id, key: made.key, name: called }].concat(WildBrush.stored()));
        WildBrush.show('Share your brush', 'Your brush has a link.' +
          (held ? '' : ' This browser keeps nothing, so it cannot be deleted later.'),
          location.origin + location.pathname + '?b=' + made.id);
      }).catch(function (error) {
        WildBrush.show('Share your brush', WildBrush.said(error.message), null);
      });
    }, 0);
  },

  WildBrushCopy: function (text) {
    var words = UTF8ToString(text);
    if (navigator.clipboard) navigator.clipboard.writeText(words).catch(function () {});
  },

  WildBrushReport__deps: ['$WildBrush'],
  WildBrushReport: function () {
    var id = WildBrush.id;
    if (!id) return;
    setTimeout(function () {
      if (!confirm('Report this brush as something that should not be shared?')) return;
      WildBrush.ask('/api/brushes/' + id + '/report', { method: 'POST' }).then(function () {
        WildBrush.show('Reported', 'Thank you.', null);
      }, function (error) { alert(WildBrush.said(error.message)); });
    }, 0);
  }
});
