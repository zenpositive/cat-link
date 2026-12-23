(() => {
  "use strict";
  const VDO = "https://vdo.ninja", HOST = "https://catlink.invalid";
  if (window.top === window || window.parent !== window.top || location.origin !== VDO || !window.name.startsWith("catlink ")) return;

  const tell = message => window.parent.postMessage(message, HOST);
  const Peer = window.RTCPeerConnection;
  window.RTCPeerConnection = class extends Peer {
    constructor(config, ...rest) {
      super(config, ...rest);
      if (config && config.iceServers) tell({ catlink: "servers", list: JSON.parse(JSON.stringify(config.iceServers)) });
    }
  };

  addEventListener("message", e => {
    if (e.source === window.parent && e.origin === HOST && e.data && e.data.catlink === "kick" && Object.hasOwn(session.pcs, e.data.uuid)) session.closePC(e.data.uuid);
  });

  const devices = navigator.mediaDevices;
  if (!devices) return;
  devices.getUserMedia = () => Promise.reject(new DOMException("Not used", "NotAllowedError"));
  devices.getDisplayMedia = async () => {
    if (window.name !== "catlink share") throw new DOMException("Not used", "NotAllowedError");
    const track = new MediaStreamTrackGenerator({ kind: "video" }), pipe = track.writable.getWriter(), black = new Uint8Array(64 * 36 * 3 / 2);
    black.fill(16, 0, 64 * 36);
    black.fill(128, 64 * 36);
    pipe.write(new VideoFrame(black, { format: "NV12", codedWidth: 64, codedHeight: 36, timestamp: 0 }));
    tell({ catlink: "live" });
    return new MediaStream([track]);
  };
})();
