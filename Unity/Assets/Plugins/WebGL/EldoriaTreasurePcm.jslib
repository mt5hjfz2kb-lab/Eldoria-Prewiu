mergeInto(LibraryManager.library, {
  $EldoriaTreasurePcm: {
    panels: Object.create(null),
    context: null, pendingResume: null, unlock: null,
    events: ['click','pointerup','touchend','keydown'],
    attach: function () {
      if (this.unlock) return;
      var self = this;
      this.unlock = function (event) {
        if (!event.isTrusted ||
            (event.type !== 'keydown' && event.target !== Module.canvas)) return;
        try {
          var Type = window.AudioContext || window.webkitAudioContext;
          if (!Type) return;
          if (!self.context || self.context.state === 'closed') self.context = new Type();
          var ctx = self.context;
          if (ctx.state === 'running') return;
          var resumed = ctx.resume();
          self.pendingResume = resumed;
          resumed.then(function () {
            if (self.pendingResume === resumed) self.pendingResume = null;
          }, function () {
            if (self.pendingResume === resumed) self.pendingResume = null;
          });
        } catch (e) { /* Audio availability never blocks game presentation. */ }
      };
      this.events.forEach(function (name) { document.addEventListener(name, self.unlock, true); });
    },
    stop: function (panel) {
      if (!panel) return;
      panel.epoch++;
      if (panel.node) {
        var node = panel.node;
        panel.node = null;
        panel.gain.disconnect(); panel.gain = null;
        node.onended = null;
        try { node.stop(); } catch (e) {}
        node.disconnect();
      }
    },
    start: function (panel, cue, volume, ctx) {
      if (!ctx || ctx.state !== 'running') return false;
      var clip = panel.clips[cue];
      if (!clip) return false;
      try {
        if (clip.context !== ctx) {
          clip.buffer = ctx.createBuffer(1, clip.pcm.length, clip.rate);
          clip.buffer.getChannelData(0).set(clip.pcm);
          clip.context = ctx;
        }
        var node = ctx.createBufferSource(), gain = ctx.createGain();
        node.buffer = clip.buffer;
        gain.gain.value = Math.max(0, Math.min(1, volume));
        node.connect(gain); gain.connect(ctx.destination);
        node.onended = function () {
          if (panel.node === node) { panel.node = null; panel.gain = null; }
          node.disconnect(); gain.disconnect();
        };
        panel.node = node; panel.gain = gain;
        try { node.start(); }
        catch (error) {
          panel.node = null; panel.gain = null;
          node.onended = null;
          node.disconnect(); gain.disconnect();
          return false;
        }
        return true;
      } catch (e) { return false; }
    }
  },
  EldoriaTreasurePcmStore__deps: ['$EldoriaTreasurePcm'],
  EldoriaTreasurePcmStore: function (id, cue, ptr, length, rate) {
    var begin = ptr >>> 2;
    if (cue < 0 || cue > 2 || !ptr || (ptr & 3) || length < 1 || length > 240000 ||
        rate < 8000 || rate > 96000 || begin + length > HEAPF32.length) return 0;
    var bridge = EldoriaTreasurePcm;
    var panel = bridge.panels[id];
    if (!panel) panel = bridge.panels[id] = {clips:[], node:null, epoch:0};
    panel.clips[cue] = {pcm:HEAPF32.slice(begin,begin+length), rate:rate, context:null, buffer:null};
    bridge.attach();
    return 1;
  },
  EldoriaTreasurePcmPlay__deps: ['$EldoriaTreasurePcm'],
  EldoriaTreasurePcmPlay: function (id, cue, volume) {
    var b = EldoriaTreasurePcm, panel = b.panels[id], ctx = b.context;
    if (!panel || !panel.clips[cue] || !Number.isFinite(volume) || volume <= 0 ||
        document.visibilityState === 'hidden') return 0;
    b.stop(panel);
    if (b.start(panel, cue, volume, ctx)) return 1;
    if (!ctx || !b.pendingResume) return 0;
    var epoch = panel.epoch, deadline = performance.now() + 250;
    b.pendingResume.then(function () {
      if (b.panels[id] === panel && panel.epoch === epoch && performance.now() <= deadline &&
          document.visibilityState !== 'hidden') b.start(panel, cue, volume, ctx);
    }, function () {});
    return 2;
  },
  EldoriaTreasurePcmStop__deps: ['$EldoriaTreasurePcm'],
  EldoriaTreasurePcmStop: function (id) {
    EldoriaTreasurePcm.stop(EldoriaTreasurePcm.panels[id]);
  },
  EldoriaTreasurePcmRelease__deps: ['$EldoriaTreasurePcm'],
  EldoriaTreasurePcmRelease: function (id) {
    var b = EldoriaTreasurePcm;
    b.stop(b.panels[id]); delete b.panels[id];
    if (Object.keys(b.panels).length) return;
    if (b.unlock) b.events.forEach(function (name) { document.removeEventListener(name, b.unlock, true); });
    b.unlock = null; b.pendingResume = null;
    var ctx = b.context;
    b.context = null;
    if (ctx && ctx.state !== 'closed') ctx.close().catch(function () {});
  }
});
