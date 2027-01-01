mergeInto(LibraryManager.library, {
  WildProgress: function (done) {
    if (window.wildbrush) window.wildbrush.painting(done);
  },
  WildPreparing: function (done) {
    if (window.wildbrush) window.wildbrush.preparing(done);
  },
  WildReady: function () {
    if (window.wildbrush) window.wildbrush.ready();
  },
  WildTitle: function () {
    return window.wildtitle || 0;
  },
  WildHidden: function () {
    return document.hidden ? 1 : 0;
  },
  WildWalking: function (walking) {
    if (window.wildbrush) window.wildbrush.walking(walking !== 0);
  },
  // One write to the browser's storage at a time; what is asked meanwhile is written right after it.
  $WildStore: { busy: false, again: false },
  WildFlush__deps: ['$WildStore'],
  WildFlush: function () {
    if (WildStore.busy) { WildStore.again = true; return; }
    var write = function () {
      WildStore.busy = true;
      WildStore.again = false;
      FS.syncfs(false, function (error) {
        WildStore.busy = false;
        if (error) console.warn('Could not keep the world in browser storage: ' + error);
        if (WildStore.again) write();
      });
    };
    write();
  },
  WildOnHide: function (receiverPointer) {
    var receiver = UTF8ToString(receiverPointer);
    var hidden = function () { SendMessage(receiver, 'PageHidden'); };
    window.addEventListener('pagehide', hidden);
    // Ctrl creeps and W walks: together they close the tab. While the mouse is held, the browser asks first.
    window.addEventListener('beforeunload', function (e) {
      if (document.pointerLockElement) { e.preventDefault(); e.returnValue = ''; }
    });
    document.addEventListener('visibilitychange', function () {
      if (document.visibilityState === 'hidden') hidden();
    });
  }
});
