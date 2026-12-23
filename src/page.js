(() => {
  "use strict";
  const VDO = "https://vdo.ninja", app = window.chrome.webview;
  const $ = id => document.getElementById(id);
  const picture = $("picture"), sound = $("sound"), bar = $("bar");
  const CODECS = ["AV1", "VP9", "VP8"], SPARE = [{ urls: ["stun:stun.cloudflare.com:3478", "stun:stun.l.google.com:19302"] }];

  let intro = null, servers = [], line = null, want = null, queue = Promise.resolve();

  const tell = (...parts) => app.postMessage(parts.join("\t"));
  const note = text => tell("note", text);
  const pairs = values => Object.entries(values).map(([k, v]) => k + "=" + v);

  function meet(role, options) {
    leave();
    intro = document.createElement("iframe");
    intro.allow = "autoplay " + VDO;
    intro.name = "catlink " + role;
    intro.src = VDO + "/#" + options.concat("cleanoutput", "autostart", "iframetarget=" + encodeURIComponent(location.origin)).join("&");
    document.body.prepend(intro);
  }
  function leave() {
    const old = intro;
    intro = null;
    if (!old) return;
    old.contentWindow.postMessage({ close: "estop" }, VDO);
    setTimeout(() => old.remove(), 150);
  }
  const ask = message => { if (intro && intro.contentWindow) intro.contentWindow.postMessage(message, VDO); };

  addEventListener("message", e => {
    if (!intro || e.source !== intro.contentWindow || e.origin !== VDO || !e.data) return;
    const d = e.data;
    if (d.catlink === "servers") servers = d.list;
    else if (d.catlink === "live") tell("live");
    else if (d.dataReceived && typeof d.dataReceived.catlink === "string" && d.UUID) tell("data", d.UUID, d.dataReceived.catlink);
    else if ((d.action === "push-connection" || d.action === "view-connection") && d.UUID) tell("peer", d.UUID, d.value ? 1 : 0);
  });

  const signal = message => tell("signal", JSON.stringify(message));

  function connect(id) {
    hangUp();
    const pc = new RTCPeerConnection({ iceServers: servers.length ? servers.concat(SPARE) : SPARE, bundlePolicy: "max-bundle", rtcpMuxPolicy: "require" });
    const fast = pc.createDataChannel("fast", { negotiated: true, id: 1, ordered: false, maxRetransmits: 0, priority: "high" });
    line = { id, pc, fast, early: [], old: null };
    fast.onmessage = e => { if (typeof e.data === "string") tell("fast", e.data); };
    fast.onopen = () => tell("line", "open");
    pc.onicecandidate = e => { if (e.candidate) signal({ id, ice: e.candidate.toJSON() }); };
    pc.onconnectionstatechange = () => {
      if (!line || line.pc !== pc) return;
      tell("line", pc.connectionState);
      if (pc.connectionState === "connected") setTimeout(() => { if (line && line.pc === pc) line.loud = true; }, 800);
    };
    return line;
  }
  function hangUp() {
    const old = line;
    line = null;
    if (!old) return;
    old.pc.onicecandidate = old.pc.onconnectionstatechange = old.pc.ontrack = old.fast.onmessage = old.fast.onopen = null;
    old.pc.close();
  }

  function kinds(name) {
    const all = RTCRtpSender.getCapabilities("video").codecs, is = (c, n) => c.mimeType.toUpperCase() === "VIDEO/" + n;
    const list = [name, ...CODECS.filter(n => n !== name)].flatMap(n => all.filter(c => is(c, n) && !/profile(-id)?=[1-3]/.test(c.sdpFmtpLine || "")));
    return list.concat(all.filter(c => /\/(rtx|red|ulpfec)$/i.test(c.mimeType)));
  }
  function hurry(sdp) {
    const rates = "x-google-start-bitrate=" + Math.min(want.kbps, 10000) + ";x-google-max-bitrate=" + want.kbps, rows = sdp.split("\r\n");
    for (const [, type] of sdp.matchAll(/a=rtpmap:(\d+) (?:AV1|VP9|VP8)\/90000/g)) {
      const at = rows.findIndex(r => r.startsWith("a=fmtp:" + type + " "));
      if (at < 0) rows.splice(rows.findIndex(r => r.startsWith("a=rtpmap:" + type + " ")) + 1, 0, "a=fmtp:" + type + " " + rates);
      else rows[at] += ";" + rates;
    }
    return rows.join("\r\n").replace(/(a=fmtp:\d+ [^\r\n]*useinbandfec=1[^\r\n]*)/g, "$1;" + rates);
  }
  const stereo = sdp => sdp.replace(/(a=fmtp:\d+ [^\r\n]*useinbandfec=1[^\r\n]*)/g, "$1;stereo=1;sprop-stereo=1;maxaveragebitrate=256000\r\na=ptime:10");

  async function offer(id) {
    const { pc } = connect(id);
    const video = pc.addTransceiver(want.track, { direction: "sendonly", streams: [new MediaStream()], sendEncodings: [{ maxBitrate: want.kbps * 1000, priority: "high" }] });
    const audio = pc.addTransceiver(want.voice, { direction: "sendonly", streams: [new MediaStream()], sendEncodings: [{ maxBitrate: 256000, priority: "high" }] });
    video.setCodecPreferences(kinds(want.codec));
    audio.sender.track.enabled = true;
    await pc.setLocalDescription();
    signal({ id, sdp: pc.localDescription.toJSON() });
  }
  async function lockSize(pc) {
    const sender = pc.getSenders().find(s => s.track && s.track.kind === "video"), p = sender.getParameters();
    p.degradationPreference = "maintain-resolution";
    await sender.setParameters(p);
  }
  async function answer(m) {
    const { pc } = connect(m.id);
    pc.ontrack = e => {
      if ("jitterBufferTarget" in e.receiver) e.receiver.jitterBufferTarget = 0;
      const to = e.track.kind === "video" ? picture : sound;
      to.srcObject = new MediaStream([e.track]);
      to.play().catch(x => note(e.track.kind + " didn't start: " + x.message));
      if (to === picture) picture.requestVideoFrameCallback(() => {
        picture.hidden = false;
        tell("shown", picture.videoWidth, picture.videoHeight);
      });
    };
    await pc.setRemoteDescription(m.sdp);
    const made = await pc.createAnswer(), wide = { type: "answer", sdp: stereo(made.sdp) };
    try { await pc.setLocalDescription(wide); } catch { await pc.setLocalDescription(made); }
    signal({ id: m.id, sdp: pc.localDescription.toJSON() });
  }
  async function hear(m) {
    if (m.sdp && m.sdp.type === "offer") await answer(m);
    else if (!line || line.id !== m.id) return;
    else if (m.sdp) {
      await line.pc.setRemoteDescription({ type: "answer", sdp: hurry(m.sdp.sdp) });
      await lockSize(line.pc);
    } else if (m.ice) {
      if (!line.pc.remoteDescription) { line.early.push(m.ice); return; }
      await line.pc.addIceCandidate(m.ice);
      return;
    }
    for (const ice of line.early.splice(0)) await line.pc.addIceCandidate(ice);
  }
  const later = job => { queue = queue.then(job).catch(e => note("line: " + e.message)); };

  let room = null, full = null, pipe = null, pending = 0, last = 0, made = 0, ctx = null, sink = null, next = 0;
  const colors = { primaries: "bt709", transfer: "bt709", matrix: "bt709", fullRange: false };

  function share(width, height, fps, kbps) {
    want = { width, height, fps, kbps, codec: CODECS[0], track: new MediaStreamTrackGenerator({ kind: "video" }) };
    want.track.contentHint = "motion";
    pipe = want.track.writable.getWriter();
    pending = last = made = 0;
    ctx = new AudioContext({ sampleRate: 48000, latencyHint: 0 });
    sink = ctx.createMediaStreamDestination();
    want.voice = sink.stream.getAudioTracks()[0];
  }
  function unshare() {
    if (!want) return;
    want.track.stop();
    ctx.close();
    want = room = full = pipe = ctx = sink = null;
  }

  app.addEventListener("sharedbufferreceived", e => {
    room = e.getBuffer();
    full = new Int32Array(room, 0, 16);
    tell("room");
    setTimeout(check, 200, CODECS.filter(n => kinds(n).some(c => c.mimeType.toUpperCase() === "VIDEO/" + n)));
  });

  function feed(slot, at, width, height, time) {
    if (!room || !pipe) return;
    if (pending < 2 && line) {
      last = Math.max(time, last + 1);
      const frame = new VideoFrame(new Uint8Array(room, at, width * height * 3 / 2), { format: "NV12", codedWidth: width, codedHeight: height, timestamp: last, colorSpace: colors });
      pending++;
      made++;
      pipe.write(frame).then(() => pending--, () => { pending--; frame.close(); });
    }
    full[slot] = 0;
  }

  function play(text) {
    if (!sink || !line || !line.loud) return;
    const raw = atob(text), n = raw.length >> 2, buffer = ctx.createBuffer(2, n, 48000), left = buffer.getChannelData(0), right = buffer.getChannelData(1);
    for (let i = 0, k = 0; i < n; i++, k += 4) {
      left[i] = ((raw.charCodeAt(k) | raw.charCodeAt(k + 1) << 8) << 16 >> 16) / 32768;
      right[i] = ((raw.charCodeAt(k + 2) | raw.charCodeAt(k + 3) << 8) << 16 >> 16) / 32768;
    }
    const now = ctx.currentTime;
    if (next < now + .003) next = now + .012;
    if (next > now + .08) return;
    const source = ctx.createBufferSource();
    source.buffer = buffer;
    source.connect(sink);
    source.start(next);
    next += n / 48000;
  }

  const wait = ms => new Promise(go => setTimeout(go, ms));

  async function trial(name) {
    const { width, height, fps } = want, a = new RTCPeerConnection(), b = new RTCPeerConnection(), screen = document.createElement("video");
    const track = new MediaStreamTrackGenerator({ kind: "video" }), out = track.writable.getWriter(), bands = [[63, 102, 240], [172, 42, 26], [32, 240, 118], [180, 128, 128]], data = new Uint8Array(width * height * 3 / 2);
    for (let y = 0; y < height; y++) for (let i = 0; i < 4; i++) data.fill(bands[i][0], y * width + i * width / 4, y * width + (i + 1) * width / 4);
    for (let y = 0, at = width * height; y < height / 2; y++) for (let x = 0; x < width; x += 2) {
      const c = bands[Math.min(3, x * 4 / width | 0)];
      data[at++] = c[1];
      data[at++] = c[2];
    }
    const pen = new OffscreenCanvas(32, 18).getContext("2d", { willReadFrequently: true });
    const shot = () => new VideoFrame(data, { format: "NV12", codedWidth: width, codedHeight: height, timestamp: Math.round(performance.now() * 1000), colorSpace: colors });
    const look = what => {
      pen.fillRect(0, 0, 32, 18);
      pen.drawImage(what, 0, 0, 32, 18);
      const d = pen.getImageData(0, 0, 32, 18).data;
      return [0, 1, 2, 3].flatMap(i => { const k = (13 * 32 + 4 + i * 8) * 4; return [d[k], d[k + 1], d[k + 2]]; });
    };
    const still = shot(), truth = look(still);
    still.close();
    let busy = 0, timer = 0;
    try {
      a.onicecandidate = e => b.addIceCandidate(e.candidate).catch(() => { });
      b.onicecandidate = e => a.addIceCandidate(e.candidate).catch(() => { });
      const playing = new Promise(go => { b.ontrack = e => { screen.muted = true; screen.onplaying = go; screen.srcObject = new MediaStream([e.track]); screen.play().catch(() => { }); }; });
      a.addTransceiver(track, { direction: "sendonly" }).setCodecPreferences(kinds(name).filter(c => c.mimeType.toUpperCase() === "VIDEO/" + name || /\/rtx$/i.test(c.mimeType)));
      await a.setLocalDescription();
      await b.setRemoteDescription(a.localDescription);
      await b.setLocalDescription();
      await a.setRemoteDescription({ type: "answer", sdp: hurry(b.localDescription.sdp) });
      timer = setInterval(() => {
        if (busy > 1) return;
        const frame = shot();
        busy++;
        out.write(frame).then(() => busy--, () => { busy--; frame.close(); });
      }, 1000 / fps);
      if (await Promise.race([playing, wait(8000).then(() => "late")]) === "late") return "nothing came out";
      await wait(1200);
      const off = Math.max(...look(screen).map((v, i) => Math.abs(v - truth[i])));
      let cost = "";
      (await a.getStats()).forEach(s => { if (s.type === "outbound-rtp" && s.framesEncoded) cost = (s.totalEncodeTime * 1000 / s.framesEncoded).toFixed(1) + " ms a frame, " + s.framesEncoded + " frames, " + (s.encoderImplementation || ""); });
      note("check: " + name + " " + width + "x" + height + " at " + fps + ": " + (off < 48 ? "good" : "wrong colors") + ", " + cost + ", off by " + off);
      return off < 48 ? "good" : "wrong colors";
    } finally {
      clearInterval(timer);
      a.close();
      b.close();
      track.stop();
      screen.srcObject = null;
    }
  }
  async function check(names) {
    const now = want;
    for (const name of names) {
      if (want !== now || line) return;
      const state = await trial(name).catch(e => { note("check: " + name + " could not run, " + e.message); return ""; });
      if (want !== now || line) return;
      now.codec = name;
      if (state === "good" || state === "") return;
    }
  }

  const candidate = c => c ? c.candidateType + "/" + (c.relayProtocol || c.protocol) + (String(c.address || c.ip || "").includes(":") ? "/v6" : "") : "none";

  async function stats() {
    const now = line;
    if (!now) return;
    const all = await now.pc.getStats(), one = (type, kind) => { let hit; all.forEach(s => { if (s.type === type && (!kind || s.kind === kind)) hit = s; }); return hit || {}; };
    if (line !== now) return;
    const way = one("transport"), pair = all.get(way.selectedCandidatePairId) || {}, here = all.get(pair.localCandidateId), there = all.get(pair.remoteCandidateId), offers = { host: 0, srflx: 0, prflx: 0, relay: 0 };
    all.forEach(s => { if (s.type === "remote-candidate") offers[s.candidateType]++; });
    const out = one("outbound-rtp", "video"), got = one("inbound-rtp", "video"), v = want ? out : got, voice = one("inbound-rtp", "audio");
    const was = now.old && now.old.id === v.id ? now.old : null, span = was ? (v.timestamp - was.timestamp) / 1000 : 0, per = key => span > 0 ? ((v[key] || 0) - (was[key] || 0)) / span : 0;
    const each = (total, count, scale = 1000) => was && v[count] > was[count] ? ((v[total] || 0) - (was[total] || 0)) * scale / (v[count] - was[count]) : 0;
    const puts = made - (now.made || 0);
    now.made = made;
    now.old = v;
    if (!span) return;
    const back = one("remote-inbound-rtp", "video"), common = {
      codec: (all.get(v.codecId) || { mimeType: "video/none" }).mimeType.slice(6).toUpperCase(), size: (v.frameWidth || 0) + "x" + (v.frameHeight || 0),
      way: here && there ? (here.candidateType === "relay" || there.candidateType === "relay" ? "relay" : "direct") : "none", here: candidate(here), there: candidate(there),
      offers: offers.host + " own " + (offers.srflx + offers.prflx) + " public " + offers.relay + " relay", trip: Math.round((pair.currentRoundTripTime || 0) * 1000)
    };
    if (want) tell("stats", ...pairs({
      ...common, fps: per("framesEncoded").toFixed(0), kbps: (per("bytesSent") * 8 / 1000).toFixed(0), cost: each("totalEncodeTime", "framesEncoded").toFixed(1), quality: each("qpSum", "framesEncoded", 1).toFixed(0),
      held: out.qualityLimitationReason || "none", whole: out.keyFramesEncoded || 0, asked: (out.pliCount || 0) + (out.firCount || 0), lost: ((back.fractionLost || 0) * 100).toFixed(1), again: out.retransmittedPacketsSent || 0,
      given: span > 0 ? (puts / span).toFixed(0) : 0, coder: out.encoderImplementation || "", room: Math.round((pair.availableOutgoingBitrate || 0) / 1000)
    }));
    else tell("stats", ...pairs({
      ...common, fps: per("framesDecoded").toFixed(0), arrived: per("framesReceived").toFixed(0), dropped: per("framesDropped").toFixed(0), kbps: (per("bytesReceived") * 8 / 1000).toFixed(0), cost: each("totalDecodeTime", "framesDecoded").toFixed(1),
      waits: each("jitterBufferDelay", "jitterBufferEmittedCount").toFixed(1), inside: each("totalProcessingDelay", "framesDecoded").toFixed(1), whole: got.keyFramesDecoded || 0, asked: got.pliCount || 0, lost: got.packetsLost || 0, again: got.nackCount || 0,
      freezes: got.freezeCount || 0, coder: got.decoderImplementation || "", card: got.powerEfficientDecoder ? 1 : 0, voice: Math.round((voice.jitterBufferDelay || 0) * 1000 / (voice.jitterBufferEmittedCount || 1)), gaps: voice.concealmentEvents || 0
    }));
  }

  const small = new OffscreenCanvas(64, 36).getContext("2d", { willReadFrequently: true });
  small.imageSmoothingQuality = "high";
  function sketch() {
    if (!picture.videoWidth) return tell("seen", 0, 0, "");
    small.drawImage(picture, 0, 0, 64, 36);
    const d = small.getImageData(0, 0, 64, 36).data, cells = new Array(144).fill(0);
    let most = 0, all = 0;
    for (let i = 0; i < 2304; i++) {
      const light = d[i * 4] * .2126 + d[i * 4 + 1] * .7152 + d[i * 4 + 2] * .0722;
      most = Math.max(most, light);
      all += light;
      cells[(i / 256 | 0) * 16 + (i % 64 >> 2)] += light / 16;
    }
    tell("seen", Math.round(most), Math.round(all / 2304), cells.map(c => Math.min(15, c >> 4).toString(16)).join(""));
  }

  let going = 0, hot = null;
  function show(icon, head, detail, ping, frames, way, actions) {
    clearTimeout(going);
    const fresh = bar.hidden || bar.classList.contains("going") || $("head").textContent !== head;
    $("mark").firstElementChild.setAttribute("d", icon);
    $("head").textContent = head;
    $("detail").textContent = detail;
    $("facts").hidden = !ping;
    [ping, frames, way].forEach((v, i) => { $("facts").querySelectorAll("dd")[i].textContent = v; });
    const row = actions ? actions.split("|") : [], now = [...$("do").children].map(b => b.dataset.do + ":" + b.textContent).join("|");
    if (now !== actions) $("do").replaceChildren(...row.map(a => {
      const b = document.createElement("b"), [name, label] = a.split(":");
      b.dataset.do = name;
      b.append(document.createElement("span"));
      b.firstChild.textContent = label;
      if (name === "keep") b.className = "main";
      return b;
    }));
    bar.classList.remove("going");
    bar.hidden = false;
    if (fresh) for (const part of [bar, ...bar.children]) { part.style.animation = "none"; part.offsetWidth; part.style.animation = ""; }
  }
  function hide() {
    if (bar.hidden || bar.classList.contains("going")) return;
    bar.classList.add("going");
    going = setTimeout(() => { bar.hidden = true; bar.classList.remove("going"); }, 175);
  }
  const under = (x, y) => { const e = document.elementFromPoint(x, y); return e && !bar.hidden ? e.closest("[data-do]") : null; };
  function hover(x, y) {
    const now = x < 0 ? null : under(x, y);
    if (now === hot) return;
    if (hot) hot.classList.remove("hot", "down");
    hot = now;
    if (hot) hot.classList.add("hot");
    tell("over", hot ? 1 : 0);
  }
  function press(x, y, down) {
    const now = under(x, y);
    if (down) {
      if (now) now.classList.add("down");
      else tell("do", "picture");
      return;
    }
    const was = document.querySelector("#do .down");
    if (was) was.classList.remove("down");
    if (was && was === now) tell("do", was.dataset.do);
  }

  let pads = new Set();
  const PAD = ["A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "LS", "RS", "Up", "Down", "Left", "Right"];
  addEventListener("gamepadconnected", () => {
    if (pads.timer || want) return;
    pads.timer = setInterval(() => {
      const now = new Set(), press = (id, value) => { if (value > (pads.has(id) ? .4 : .5)) now.add(id); };
      for (const g of navigator.getGamepads()) {
        if (!g || !g.connected || /xinput/i.test(g.id)) continue;
        g.buttons.forEach((b, i) => { if (PAD[i]) press(PAD[i], b.pressed ? 1 : b.value); });
        const [lx, ly, rx, ry] = g.axes;
        [["LSLeft", -lx], ["LSRight", lx], ["LSUp", -ly], ["LSDown", ly], ["RSLeft", -rx], ["RSRight", rx], ["RSUp", -ry], ["RSDown", ry]].forEach(p => press(...p));
      }
      for (const id of pads) if (!now.has(id)) tell("pad", id, 0);
      for (const id of now) if (!pads.has(id)) tell("pad", id, 1);
      now.timer = pads.timer;
      pads = now;
    }, 4);
  });

  const commands = {
    f(slot, at, width, height, time) { feed(+slot, +at, +width, +height, +time); },
    fast(text) { if (line && line.fast.readyState === "open" && line.fast.bufferedAmount < 65536) line.fast.send(text); },
    sound: play,
    share(id, password, kbps, width, height, fps) {
      share(+width, +height, +fps, +kbps);
      meet("share", ["push=" + id, "password=" + password, "screenshare", "nosettings", "nohangupbutton", "maxviewers=3", "outboundaudiobitrate=6", "lowlatency"]);
    },
    visit(id, password) { meet("visit", ["view=" + id, "password=" + password, "novideo", "noaudio", "nocontrols", "transparent", "lowlatency"]); },
    stop() { hangUp(); leave(); unshare(); picture.srcObject = sound.srcObject = null; picture.hidden = true; },
    send(uuid, text) { ask({ sendData: { catlink: text }, type: want ? "pcs" : "rpcs", UUID: uuid }); },
    kick(uuid) { setTimeout(ask, 400, { catlink: "kick", uuid }); },
    line(id) { later(() => offer(+id)); },
    hangup() { hangUp(); },
    signal(text) { const m = JSON.parse(text); later(() => hear(m)); },
    stats() { stats().catch(() => { }); },
    look: sketch, show, hide,
    hover(x, y) { hover(+x, +y); },
    press(x, y, down) { press(+x, +y, down === "1"); }
  };
  app.addEventListener("message", e => {
    const [name, ...rest] = e.data.split("\t");
    if (name[0] === "f" && name[1] === " ") return commands.f(...name.split(" ").slice(1));
    if (Object.hasOwn(commands, name)) commands[name](...rest);
  });

  tell("ready");
})();
