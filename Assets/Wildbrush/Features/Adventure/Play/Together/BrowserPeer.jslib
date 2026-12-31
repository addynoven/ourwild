// The browser's RTCPeerConnection for BrowserPeer.cs. The game asks in every frame; nothing here calls into it.
// States are those of PeerState: 0 linking, 1 open, 2 failed.
mergeInto(LibraryManager.library, {
  $WildPeers: {
    next: 1,
    all: {},
    largest: 16 * 1024,
    looseLimit: 64 * 1024,
    inboxLimit: 256,

    can: function () {
      return typeof RTCPeerConnection === 'function';
    },

    alive: function (id, peer) {
      return WildPeers.all[id] === peer && peer.state !== 2;
    },

    fail: function (id, peer) {
      if (WildPeers.alive(id, peer)) peer.state = 2;
    },

    pushSignal: function (id, peer, text) {
      if (WildPeers.alive(id, peer)) peer.signals.push(new TextEncoder().encode(text));
    },

    addCandidate: function (peer, init) {
      if (!peer.pc) return;
      try {
        peer.pc.addIceCandidate(init).catch(function () { });
      } catch (e) { }
    },

    flushPending: function (peer) {
      var list = peer.pending;
      peer.pending = [];
      for (var i = 0; i < list.length; i++) WildPeers.addCandidate(peer, list[i]);
    },

    detach: function (peer) {
      var channels = [peer.whole, peer.loose];
      for (var i = 0; i < channels.length; i++) {
        var channel = channels[i];
        if (!channel) continue;
        channel.onopen = null;
        channel.onclose = null;
        channel.onmessage = null;
        channel.onerror = null;
      }
      if (peer.pc) {
        peer.pc.onicecandidate = null;
        peer.pc.onconnectionstatechange = null;
        peer.pc.ondatachannel = null;
      }
    }
  },

  WildPeerCan__deps: ['$WildPeers'],
  WildPeerCan: function () {
    return WildPeers.can() ? 1 : 0;
  },

  WildPeerStart__deps: ['$WildPeers'],
  WildPeerStart: function (offers, stun) {
    if (!WildPeers.can()) return 0;
    var id = WildPeers.next++;
    var peer = WildPeers.all[id] = {
      pc: null,
      whole: null,
      loose: null,
      state: 0,
      offers: offers !== 0,
      remoteReady: false,
      pending: [],
      signals: [],
      inbox: []
    };
    var alive = function () { return WildPeers.alive(id, peer); };
    var fail = function () { WildPeers.fail(id, peer); };
    var servers = [];
    var raw = stun ? UTF8ToString(stun) : '';
    var parts = raw.split('\n');
    for (var i = 0; i < parts.length; i++) {
      if (parts[i]) servers.push({ urls: parts[i] });
    }
    try {
      var pc = peer.pc = new RTCPeerConnection({ iceServers: servers });
      pc.onicecandidate = function (event) {
        if (!alive()) return;
        var c = event.candidate;
        if (!c || !c.candidate) return;
        WildPeers.pushSignal(id, peer, 'c' + (c.sdpMid || '') + '\n' + c.candidate);
      };
      pc.onconnectionstatechange = function () {
        if (!alive()) return;
        var s = pc.connectionState;
        if (s === 'failed' || s === 'closed') fail();
      };
      var checkOpen = function () {
        if (!alive()) return;
        if (peer.whole.readyState === 'open' && peer.loose.readyState === 'open') peer.state = 1;
      };
      var onClose = function () {
        if (!alive()) return;
        if (peer.state === 1) fail();
      };
      var onMessage = function (event) {
        if (!alive()) return;
        if (!(event.data instanceof ArrayBuffer)) return;
        var bytes = new Uint8Array(event.data);
        if (bytes.length > WildPeers.largest) return;
        if (peer.inbox.length >= WildPeers.inboxLimit) peer.inbox.shift();
        peer.inbox.push(bytes);
      };
      var wire = function (channel) {
        channel.binaryType = 'arraybuffer';
        channel.onopen = checkOpen;
        channel.onclose = onClose;
        channel.onmessage = onMessage;
        return channel;
      };
      peer.whole = wire(pc.createDataChannel('whole', { negotiated: true, id: 0, ordered: true }));
      peer.loose = wire(pc.createDataChannel('loose', { negotiated: true, id: 1, ordered: false, maxRetransmits: 0 }));
      if (peer.offers) {
        pc.createOffer().then(function (offer) {
          if (!alive()) return;
          return pc.setLocalDescription(offer).then(function () {
            if (!alive()) return;
            WildPeers.pushSignal(id, peer, 'o' + (pc.localDescription ? pc.localDescription.sdp : offer.sdp));
          });
        }).catch(fail);
      }
    } catch (e) {
      fail();
    }
    return id;
  },

  WildPeerState__deps: ['$WildPeers'],
  WildPeerState: function (id) {
    var peer = WildPeers.all[id];
    return peer ? peer.state : 2;
  },

  WildPeerSignal__deps: ['$WildPeers'],
  WildPeerSignal: function (id, signal) {
    var peer = WildPeers.all[id];
    if (!peer || !WildPeers.alive(id, peer) || !signal) return;
    var text = UTF8ToString(signal);
    if (!text) return;
    var kind = text.charAt(0);
    var body = text.slice(1);
    var alive = function () { return WildPeers.alive(id, peer); };
    var fail = function () { WildPeers.fail(id, peer); };
    if (kind === 'o') {
      if (peer.offers || !body) { fail(); return; }
      try {
        peer.pc.setRemoteDescription({ type: 'offer', sdp: body }).then(function () {
          if (!alive()) return;
          peer.remoteReady = true;
          WildPeers.flushPending(peer);
          return peer.pc.createAnswer();
        }).then(function (answer) {
          if (!alive() || !answer) return;
          return peer.pc.setLocalDescription(answer).then(function () {
            if (!alive()) return;
            WildPeers.pushSignal(id, peer, 'a' + (peer.pc.localDescription ? peer.pc.localDescription.sdp : answer.sdp));
          });
        }).catch(fail);
      } catch (e) {
        fail();
      }
    } else if (kind === 'a') {
      if (!peer.offers || !body) { fail(); return; }
      try {
        peer.pc.setRemoteDescription({ type: 'answer', sdp: body }).then(function () {
          if (!alive()) return;
          peer.remoteReady = true;
          WildPeers.flushPending(peer);
        }).catch(fail);
      } catch (e) {
        fail();
      }
    } else if (kind === 'c') {
      var nl = body.indexOf('\n');
      if (nl < 0) return;
      var mid = body.slice(0, nl);
      var candidate = body.slice(nl + 1);
      if (!candidate) return;
      var init = { candidate: candidate };
      if (mid) init.sdpMid = mid;
      if (peer.remoteReady) WildPeers.addCandidate(peer, init);
      else peer.pending.push(init);
    }
  },

  // How long the next signal is, or -1 when there is none.
  WildPeerNextSignal__deps: ['$WildPeers'],
  WildPeerNextSignal: function (id) {
    var peer = WildPeers.all[id];
    return peer && peer.signals.length ? peer.signals[0].length : -1;
  },

  WildPeerTakeSignal__deps: ['$WildPeers'],
  WildPeerTakeSignal: function (id, into) {
    var peer = WildPeers.all[id];
    if (!peer || !peer.signals.length) return;
    var one = peer.signals.shift();
    if (one.length) HEAPU8.set(one, into);
  },

  WildPeerSend__deps: ['$WildPeers'],
  WildPeerSend: function (id, pointer, offset, count, loose) {
    var peer = WildPeers.all[id];
    if (!peer || peer.state !== 1) return;
    var channel = loose ? peer.loose : peer.whole;
    if (!channel || channel.readyState !== 'open') return;
    if (loose && channel.bufferedAmount > WildPeers.looseLimit) return;
    if (count < 0 || count > WildPeers.largest) return;
    // A copy: the game's memory moves on, and a data channel may not take a view of a shared or growing one.
    var bytes = HEAPU8.slice(pointer + offset, pointer + offset + count);
    try {
      channel.send(bytes);
    } catch (e) { }
  },

  // How long the next message is, or -1 when there is none.
  WildPeerNext__deps: ['$WildPeers'],
  WildPeerNext: function (id) {
    var peer = WildPeers.all[id];
    return peer && peer.inbox.length ? peer.inbox[0].length : -1;
  },

  WildPeerTake__deps: ['$WildPeers'],
  WildPeerTake: function (id, into) {
    var peer = WildPeers.all[id];
    if (!peer || !peer.inbox.length) return;
    var one = peer.inbox.shift();
    if (one.length) HEAPU8.set(one, into);
  },

  WildPeerClose__deps: ['$WildPeers'],
  WildPeerClose: function (id) {
    var peer = WildPeers.all[id];
    if (!peer) return;
    delete WildPeers.all[id];
    peer.state = 2;
    peer.pending = [];
    peer.signals = [];
    peer.inbox = [];
    WildPeers.detach(peer);
    var close = function (one) {
      if (!one) return;
      try { one.close(); } catch (e) { }
    };
    close(peer.whole);
    close(peer.loose);
    close(peer.pc);
    peer.whole = null;
    peer.loose = null;
    peer.pc = null;
  }
});
