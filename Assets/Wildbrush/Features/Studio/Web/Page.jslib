mergeInto(LibraryManager.library, {
  WildProgress: function (done) {
    if (window.wildbrush) window.wildbrush.painting(done);
  },
  WildReady: function () {
    if (window.wildbrush) window.wildbrush.ready();
  },
  WildWalking: function (walking) {
    if (window.wildbrush) window.wildbrush.walking(walking !== 0);
  },
  WildFlush: function () {
    FS.syncfs(false, function (error) {
      if (error) console.warn('Could not keep the world in browser storage: ' + error);
    });
  },
  WildOnHide: function (receiverPointer) {
    var receiver = UTF8ToString(receiverPointer);
    var hidden = function () { SendMessage(receiver, 'PageHidden'); };
    window.addEventListener('pagehide', hidden);
    document.addEventListener('visibilitychange', function () {
      if (document.visibilityState === 'hidden') hidden();
    });
  }
});
