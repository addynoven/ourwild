// The browser's WebSocket for BrowserWire.cs. The game asks in every frame; nothing here calls into it.
// States are those of WireState: 0 closed, 1 opening, 2 open, 3 lost.
mergeInto(LibraryManager.library, {
  $WildWires: { next: 1, all: {}, largest: 128 * 1024 },

  WildWireOpen__deps: ['$WildWires'],
  WildWireOpen: function (address) {
    var id = WildWires.next++;
    var wire = WildWires.all[id] = { socket: null, state: 1, inbox: [] };
    var lost = function () { if (wire.state !== 0) wire.state = 3; };
    try {
      var socket = wire.socket = new WebSocket(UTF8ToString(address));
      socket.binaryType = 'arraybuffer';
      socket.onopen = function () { if (wire.state === 1) wire.state = 2; };
      socket.onerror = lost;
      socket.onclose = lost;
      socket.onmessage = function (event) {
        var text = typeof event.data === 'string';
        var bytes = text ? new TextEncoder().encode(event.data) : new Uint8Array(event.data);
        if (bytes.length > WildWires.largest) { lost(); socket.close(); return; }
        wire.inbox.push({ text: text, bytes: bytes });
      };
    } catch (e) {
      wire.state = 3; // a wrong address is a lost line, as on a computer
    }
    return id;
  },

  WildWireState__deps: ['$WildWires'],
  WildWireState: function (id) {
    var wire = WildWires.all[id];
    return wire ? wire.state : 0;
  },

  WildWireSend__deps: ['$WildWires'],
  WildWireSend: function (id, pointer, offset, count, text) {
    var wire = WildWires.all[id];
    if (!wire || wire.state !== 2) return;
    // A copy: the game's memory moves on, and a WebSocket may not take a view of a shared or growing one.
    var bytes = HEAPU8.slice(pointer + offset, pointer + offset + count);
    wire.socket.send(text ? new TextDecoder().decode(bytes) : bytes);
  },

  // How long the next message is, or -1 when there is none.
  WildWireNext__deps: ['$WildWires'],
  WildWireNext: function (id) {
    var wire = WildWires.all[id];
    return wire && wire.inbox.length ? wire.inbox[0].bytes.length : -1;
  },

  // Copies the next message out; 1 when it was text.
  WildWireTake__deps: ['$WildWires'],
  WildWireTake: function (id, into) {
    var wire = WildWires.all[id];
    if (!wire || !wire.inbox.length) return 0;
    var one = wire.inbox.shift();
    HEAPU8.set(one.bytes, into);
    return one.text ? 1 : 0;
  },

  // What was sent last still goes out: the browser closes after its queue.
  WildWireClose__deps: ['$WildWires'],
  WildWireClose: function (id) {
    var wire = WildWires.all[id];
    if (!wire) return;
    delete WildWires.all[id];
    wire.state = 0;
    if (!wire.socket) return;
    wire.socket.onmessage = null;
    try { wire.socket.close(1000); } catch (e) { }
  }
});
