mergeInto(LibraryManager.library, {
  WildVisiting: function () {
    return window.wildbrush && window.wildbrush.visiting ? 1 : 0;
  },
  WildAwaitWorld: function () {
    if (window.wildbrush) window.wildbrush.awaiting();
  },
  WildVisitFailed: function (newer) {
    if (window.wildbrush) window.wildbrush.visitFailed(newer !== 0);
  },
  WildWorld: function (file, length) {
    if (window.wildbrush) window.wildbrush.world(HEAPU8.slice(file, file + length));
  },
  WildPhoto: function (png, length) {
    if (window.wildbrush) window.wildbrush.photo(HEAPU8.slice(png, png + length));
  },
  WildOwn: function (painted, kept) {
    if (window.wildbrush) window.wildbrush.own(painted !== 0, kept !== 0);
  },
  WildKept: function () {
    FS.syncfs(false, function (error) {
      if (error) console.warn('Could not keep the world in browser storage: ' + error);
      if (window.wildbrush) window.wildbrush.kept(!error);
    });
  }
});
