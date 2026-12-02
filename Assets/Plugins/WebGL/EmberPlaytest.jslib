mergeInto(LibraryManager.library, {
  EmberPlaytestStatus: function (json) {
    window.__emberPlaytest = JSON.parse(UTF8ToString(json));
  }
});
