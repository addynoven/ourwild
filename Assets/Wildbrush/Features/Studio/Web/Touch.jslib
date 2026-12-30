mergeInto(LibraryManager.library, {
  WildTouch: function (state) {
    if (window.wildtouch) window.wildtouch.state(JSON.parse(UTF8ToString(state)));
  },
  WildTouchReady: function (receiver) {
    var name = UTF8ToString(receiver);
    if (window.wildtouch) window.wildtouch.game(function (message) { SendMessage(name, 'Touch', message); });
  }
});
