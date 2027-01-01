mergeInto(LibraryManager.library, {
  WildClipCopy: function (words) {
    if (window.wildclip) window.wildclip.copy(UTF8ToString(words));
  },
  WildClipPaste: function () {
    if (window.wildclip) window.wildclip.paste();
  },
  WildClipCopied: function () {
    return window.wildclip && window.wildclip.copied() ? 1 : 0;
  },
  WildClipPasted: function () {
    var words = window.wildclip ? window.wildclip.pasted() : null;
    if (words === null) return 0;
    var size = lengthBytesUTF8(words) + 1, at = _malloc(size);
    stringToUTF8(words, at, size);
    return at;
  },
  WildClipWants: function (wanted) {
    if (window.wildclip) window.wildclip.wants(wanted !== 0);
  },
  WildClipBoxed: function () {
    return window.wildclip && window.wildclip.boxed() ? 1 : 0;
  }
});
