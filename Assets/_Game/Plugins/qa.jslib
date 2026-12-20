mergeInto(LibraryManager.library, {
  // ?stress test mode: results go to window.__qaLog so a test page can read them
  QaReport: function (ptr) {
    var s = UTF8ToString(ptr);
    (window.__qaLog = window.__qaLog || []).push(s);
  }
});
