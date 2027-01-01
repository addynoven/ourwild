// Copy and paste for the friends' sheet. Loaded before the game, so that its keys are seen first: the game
// keeps every key for itself, and then the browser never pastes.
(function (root) {
  'use strict';
  function clip(window, document, navigator) {
    var wanted = false, copied = false, pasted = null, box = null;

    function shut() {
      if (box) box.remove();
      box = null;
    }

    // A box of the page: the words to copy, selected, or an empty place to paste into.
    function show(title, words, use) {
      shut();
      box = document.createElement('div');
      box.setAttribute('style', 'position:fixed;inset:0;z-index:50;display:flex;flex-direction:column;gap:12px;' +
        'align-items:center;justify-content:center;background:rgba(43,26,38,.85);padding:20px');
      var line = document.createElement('p'), area = document.createElement('textarea'), row = document.createElement('div');
      line.textContent = title;
      area.value = words;
      area.setAttribute('style', 'width:min(520px,90vw);height:110px;font-size:16px;padding:8px');
      if (!use) area.setAttribute('readonly', '');
      function button(text, press) {
        var made = document.createElement('button');
        made.textContent = text;
        made.setAttribute('style', 'font:inherit;padding:6px 18px;margin:0 6px');
        made.addEventListener('click', press);
        row.appendChild(made);
      }
      if (use) button('Use', function () { pasted = area.value; shut(); });
      button('Close', shut);
      box.appendChild(line);
      box.appendChild(area);
      box.appendChild(row);
      // In full screen only what is inside the full screen element is seen.
      (document.fullscreenElement || document.body).appendChild(box);
      area.focus();
      area.select();
    }

    // The old way, for a browser without the clipboard or one that refuses it.
    function byHand(words) {
      var area = document.createElement('textarea');
      area.value = words;
      area.setAttribute('readonly', '');
      area.setAttribute('style', 'position:fixed;opacity:0');
      document.body.appendChild(area);
      area.focus();
      area.select();
      var done = false;
      try { done = document.execCommand('copy'); } catch (e) {}
      area.remove();
      return done;
    }

    // While a box is up or the line wants a paste, these keys stay the browser's.
    window.addEventListener('keydown', function (e) {
      var paste = (e.ctrlKey || e.metaKey) && (e.key === 'v' || e.key === 'V');
      if (box) {
        e.stopImmediatePropagation();
        if (e.key === 'Escape') shut();
      } else if (wanted && paste) e.stopImmediatePropagation();
    }, true);
    window.addEventListener('paste', function (e) {
      if (box || !wanted || !e.clipboardData) return;
      pasted = e.clipboardData.getData('text');
      e.preventDefault();
    }, true);

    return {
      copy: function (words) {
        copied = false;
        function otherwise() {
          if (byHand(words)) copied = true;
          else show('Copy this:', words, false);
        }
        if (navigator.clipboard && navigator.clipboard.writeText)
          navigator.clipboard.writeText(words).then(function () { copied = true; }, otherwise);
        else otherwise();
      },
      paste: function () {
        function otherwise() { show('Paste the code or the invitation here:', '', true); }
        if (navigator.clipboard && navigator.clipboard.readText)
          navigator.clipboard.readText().then(function (words) { pasted = words; }, otherwise);
        else otherwise();
      },
      /** True once, after the words really are in the clipboard. */
      copied: function () { var was = copied; copied = false; return was; },
      /** What was pasted, once; null when nothing was. */
      pasted: function () { var was = pasted; pasted = null; return was; },
      wants: function (now) { wanted = now; },
      boxed: function () { return !!box; }
    };
  }
  if (typeof module !== 'undefined' && module.exports) module.exports = clip;
  else root.wildclip = clip(root, root.document, root.navigator);
})(typeof window !== 'undefined' ? window : this);
