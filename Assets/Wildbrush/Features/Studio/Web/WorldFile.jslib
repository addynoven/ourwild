mergeInto(LibraryManager.library, {
  WildOffered: function () {
    if (window.wildbrush) window.wildbrush.offered();
  },
  WildRefused: function (reason) {
    if (window.wildbrush) window.wildbrush.refused(reason);
  }
});
