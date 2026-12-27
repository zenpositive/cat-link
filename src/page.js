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
    else if (d.dataReceived && typeof d.dataReceived.catlink === "string" && d.dataReceived.catlink.length < 65536 && d.UUID) tell("data", d.UUID, d.dataReceived.catlink);
    else if ((d.action === "push-connection" || d.action === "view-connection") && d.UUID) tell("peer", d.UUID, d.value ? 1 : 0);
  });

  const signal = message => tell("signal", JSON.stringify(message));

  function connect(id) {
    hangUp();
    const pc = new RTCPeerConnection({ iceServers: servers.length ? servers.concat(SPARE) : SPARE, bundlePolicy: "max-bundle", rtcpMuxPolicy: "require" });
    const fast = pc.createDataChannel("fast", { negotiated: true, id: 1, ordered: false, maxRetransmits: 0, priority: "high" });
    line = { id, pc, fast, early: [], old: null, trips: [], asked: [], silent: 0, gap: 0 };
    fast.onmessage = e => {
      if (typeof e.data !== "string") return;
      if (e.data[0] === "~") tap(e.data);
      else tell("fast", e.data);
    };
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
  function hurry(sdp, plain) {
    const rates = (plain ? "x-google-start-bitrate=5000" : "x-google-min-bitrate=" + want.kbps + ";x-google-start-bitrate=" + want.kbps) + ";x-google-max-bitrate=" + want.kbps, rows = sdp.split("\r\n");
    for (const [, type] of sdp.matchAll(/a=rtpmap:(\d+) (?:AV1|VP9|VP8)\/90000/g)) {
      const at = rows.findIndex(r => r.startsWith("a=fmtp:" + type + " "));
      if (at < 0) rows.splice(rows.findIndex(r => r.startsWith("a=rtpmap:" + type + " ")) + 1, 0, "a=fmtp:" + type + " " + rates);
      else rows[at] += ";" + rates;
    }
    return rows.join("\r\n").replace(/(a=fmtp:\d+ [^\r\n]*useinbandfec=1[^\r\n]*)/g, "$1;" + rates);
  }
  const stereo = sdp => sdp.replace(/(a=fmtp:\d+ [^\r\n]*useinbandfec=1[^\r\n]*)/g, "$1;stereo=1;sprop-stereo=1;maxaveragebitrate=256000\r\na=ptime:10");

  async function offer(id, plain) {
    const { pc } = connect(id);
    line.plain = plain;
    const video = pc.addTransceiver(want.track, { direction: "sendonly", streams: [new MediaStream()], sendEncodings: [{ maxBitrate: START * 1000, priority: "high" }] });
    const audio = pc.addTransceiver(want.voice, { direction: "sendonly", streams: [new MediaStream()], sendEncodings: [{ maxBitrate: 256000, priority: "high" }] });
    video.setCodecPreferences(kinds(want.codec));
    audio.sender.track.enabled = true;
    await pc.setLocalDescription();
    signal({ id, sdp: pc.localDescription.toJSON() });
  }
  async function lockSize(pc) {
    const sender = pc.getSenders().find(s => s.track && s.track.kind === "video"), p = sender.getParameters();
    p.degradationPreference = "maintain-framerate-and-resolution";
    try { await sender.setParameters(p); }
    catch {
      const again = sender.getParameters();
      again.degradationPreference = "maintain-resolution";
      await sender.setParameters(again);
    }
  }
  async function answer(m) {
    const { pc } = connect(m.id);
    pc.ontrack = e => {
      if ("jitterBufferTarget" in e.receiver) e.receiver.jitterBufferTarget = 0;
      const to = e.track.kind === "video" ? picture : sound;
      to.srcObject = new MediaStream([e.track]);
      to.play().catch(x => note(e.track.kind + " didn't start: " + x.message));
      if (to === picture) picture.requestVideoFrameCallback(() => {
        if (picture.hidden) picture.animate([{ opacity: 0, transform: "scale(1.06)" }, { opacity: 1, transform: "none" }], { duration: 800, easing: "cubic-bezier(.22, 1, .36, 1)" });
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
      await line.pc.setRemoteDescription({ type: "answer", sdp: hurry(m.sdp.sdp, line.plain) });
      await lockSize(line.pc);
    } else if (m.ice) {
      if (!line.pc.remoteDescription) { line.early.push(m.ice); return; }
      await line.pc.addIceCandidate(m.ice);
      return;
    }
    for (const ice of line.early.splice(0)) await line.pc.addIceCandidate(ice);
  }
  const later = job => { queue = queue.then(job).catch(e => note("line: " + e.message)); };

  let room = null, full = null, pipe = null, pending = 0, last = 0, made = 0, mouth = null, breath = 0, said = 0, upTo = 0, mute = true, heard = null;
  const colors = { primaries: "bt709", transfer: "bt709", matrix: "bt709", fullRange: false };

  function share(width, height, fps, kbps) {
    want = { width, height, fps, kbps, codec: CODECS[0], track: new MediaStreamTrackGenerator({ kind: "video" }) };
    want.track.contentHint = "motion";
    pipe = want.track.writable.getWriter();
    pending = last = made = 0;
    want.voice = new MediaStreamTrackGenerator({ kind: "audio" });
    mouth = want.voice.writable.getWriter();
    breath = setInterval(() => fill(performance.now(), 0), 10);
  }
  function unshare() {
    if (!want) return;
    clearInterval(breath);
    want.track.stop();
    want.voice.stop();
    want = room = full = pipe = mouth = heard = null;
  }

  app.addEventListener("sharedbufferreceived", e => {
    room = e.getBuffer();
    full = new Int32Array(room, 0, 16);
    tell("room");
    setTimeout(check, 200, CODECS.filter(n => kinds(n).some(c => c.mimeType.toUpperCase() === "VIDEO/" + n)));
  });

  function feed(slot, at, width, height, time) {
    if (!room || !pipe) return;
    if (height !== want.height || width !== want.width) resize(width, height);
    if (pending < 2 && line && time - last > line.gap) {
      last = Math.max(time, last + 1);
      const frame = new VideoFrame(new Uint8Array(room, at, width * height * 3 / 2), { format: "NV12", codedWidth: width, codedHeight: height, timestamp: last, colorSpace: colors });
      pending++;
      made++;
      pipe.write(frame).then(() => pending--, () => { pending--; frame.close(); });
    }
    full[slot] = 0;
  }

  function resize(width, height) {
    want.width = width;
    want.height = height;
    if (line && line.pace) Object.assign(line.pace, { step: 0, scale: 1, seen: null });
  }

  const quiet = new Int16Array(960);
  function utter(data) {
    mouth.write(new AudioData({ format: "s16", sampleRate: 48000, numberOfChannels: 2, numberOfFrames: 480, timestamp: said++ * 10000, data })).catch(() => { });
    upTo += 10;
  }
  function fill(now, spare) {
    if (!mouth || !line || !line.loud) return false;
    if (heard !== line) {
      heard = line;
      upTo = now;
      mute = true;
    }
    if (!mute && now - upTo > 40) mute = true;
    if (mute) for (upTo = Math.max(upTo, now - 2000); upTo < now - spare;) utter(quiet);
    return true;
  }
  function play(text) {
    const now = performance.now();
    if (!fill(now, 10) || upTo > now + 80) return;
    const raw = atob(text), data = raw.length === 1920 ? new Int16Array(960) : quiet;
    for (let i = 0; i < raw.length && data !== quiet; i += 2) data[i >> 1] = raw.charCodeAt(i) | raw.charCodeAt(i + 1) << 8;
    mute = false;
    upTo += (now - upTo) * .002;
    utter(data);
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
    const puts = made - (now.made || 0), ear = now.ear || {}, late = voice.jitterBufferEmittedCount > (ear.jitterBufferEmittedCount || 0) ? (voice.jitterBufferDelay - (ear.jitterBufferDelay || 0)) * 1000 / (voice.jitterBufferEmittedCount - (ear.jitterBufferEmittedCount || 0)) : 0;
    now.ear = voice;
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
      given: span > 0 ? (puts / span).toFixed(0) : 0, loud: (one("media-source", "audio").audioLevel || 0).toFixed(3), coder: out.encoderImplementation || "", wall: Math.round(now.pace ? now.pace.wall : 0), allowed: Math.round(now.pace ? now.pace.rate : 0), queue: Math.round(now.pace ? now.pace.wait : 0)
    }));
    else tell("stats", ...pairs({
      ...common, fps: per("framesDecoded").toFixed(0), arrived: per("framesReceived").toFixed(0), dropped: per("framesDropped").toFixed(0), kbps: (per("bytesReceived") * 8 / 1000).toFixed(0), cost: each("totalDecodeTime", "framesDecoded").toFixed(1),
      waits: each("jitterBufferDelay", "jitterBufferEmittedCount").toFixed(1), inside: each("totalProcessingDelay", "framesDecoded").toFixed(1), whole: got.keyFramesDecoded || 0, asked: got.pliCount || 0, lost: got.packetsLost || 0, again: got.nackCount || 0,
      freezes: got.freezeCount || 0, coder: got.decoderImplementation || "", card: got.powerEfficientDecoder ? 1 : 0, voice: Math.round(late), gaps: voice.concealmentEvents || 0, loud: (voice.audioLevel || 0).toFixed(3)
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

  const START = 4000, LEAST = 300, LINES = [2160, 1440, 1080, 720, 540, 360, 270], VOICES = [[4000, 256], [2000, 128], [1000, 64], [0, 32]];

  function tap(text) {
    const t = performance.now(), now = line;
    if (!now) return;
    if (text[1] === "p") {
      if (!want && now.fast.readyState === "open" && now.fast.bufferedAmount < 4096) now.fast.send("~q" + text.slice(2, 20) + ":" + t.toFixed(1));
      return;
    }
    const [then, there] = text.slice(2).split(":").map(Number);
    if (!want || text[1] !== "q" || !Number.isFinite(there - then) || then > t) return;
    now.trips.push([t, there - then, t - then, then, there]);
    now.asked = now.asked.filter(x => x > then);
  }

  function queued(now, t) {
    now.trips = now.trips.filter(x => t - x[0] < 30000);
    if (!now.trips.length) return 0;
    const near = now.trips.filter(x => t - x[0] < 320), least = k => Math.min(...now.trips.map(x => x[k]));
    now.silent = now.asked.length ? t - now.asked[0] - least(2) : 0;
    if (now.silent > 400) now.still = Math.max(now.still || 0, now.silent);
    else if (now.still) {
      note("line: nothing came back for " + Math.round(now.still) + " ms");
      now.still = 0;
    }
    return now.silent > 300 ? now.silent : near.length < 2 ? 0 : Math.min(...near.map(x => x[1])) - least(1);
  }

  function passed(now, me, t) {
    const least = Math.min(...now.trips.map(x => x[1])), late = now.trips.filter(x => t - x[0] < 900 && x[1] - least > 25);
    if (late.length < 2) return 0;
    const first = late[0], last = late[late.length - 1], at = when => { const m = me.marks.findLast(x => x[0] <= when + 1); return m ? m[1] : 0; };
    const bytes = at(last[3]) - at(first[3]), took = last[4] - first[4];
    return !at(first[3]) || Math.abs(last[1] - first[1]) < 15 || (bytes < 6000 && took < 30) ? 0 : Math.max(LEAST, bytes * 8 / Math.max(1, took));
  }

  function steer(me, t, lost, flow, wait, came) {
    const full = came > 0 && came * .85 < me.rate, was = me.rate, mb = kbps => (kbps / 1000).toFixed(1), say = why => note("rate: " + mb(was) + " to " + mb(me.rate) + " Mb/s, " + why), ease = () => {
      if (full) {
        if (!me.drain) me.hits = t - me.wallAt < 20000 && Math.abs(came / me.wall - 1) < .35 ? me.hits + 1 : 1;
        me.wall = came;
        me.wallAt = t;
      }
      me.rate = Math.max(LEAST, (full ? came : me.rate) * .85);
    };
    if (me.drain) {
      if (full) {
        ease();
        if (me.rate < was * .7) say("the line lets " + mb(came) + " through");
      }
      if (wait >= 25 && t - me.drain < 4000) return 0;
      me.drain = 0;
      me.hold = t + 600;
      return wait;
    }
    const met = me.wall && t - me.wallAt < 60000 ? me.rate / me.wall : 0;
    if (flow > 150 && wait > (met > .8 && came ? 30 : 60)) {
      ease();
      me.drain = t;
      say((full ? "the line lets " + mb(came) + " through" : "a hiccup") + ", " + Math.round(wait) + " ms late");
    } else if (lost > .1 && flow > Math.max(150, me.rate * .4)) {
      me.wall = me.rate * (1 - lost);
      me.wallAt = t;
      me.rate = Math.max(LEAST, me.wall * .9);
      me.hold = t + 1000;
      say(Math.round(lost * 100) + "% of the packets got lost");
    } else if (t > me.hold && wait < 20 && flow > me.rate * (me.blur > 100 ? .55 : .7) && t - me.grown > 240) {
      me.rate = Math.max(me.rate, Math.min(want.kbps, flow * 2, me.rate * (met > 1.1 || met < .7 ? 1.25 : me.hits < 2 ? 1.08 : met > .88 ? 1.01 : 1.04)));
      me.grown = t;
    }
    return 0;
  }

  function soften(me, t, out) {
    const old = me.seen;
    if (!old || t - old[0] < 900) { if (!old) me.seen = [t, out.framesEncoded, out.qpSum, made, out.totalEncodeTime]; return; }
    const frames = out.framesEncoded - old[1], given = made - old[3], blur = frames > 0 ? (out.qpSum - old[2]) / frames : 255, cost = frames > 0 ? (out.totalEncodeTime - old[4]) * 1000 / frames : 0;
    me.seen = [t, out.framesEncoded, out.qpSum, made, out.totalEncodeTime];
    me.blur = blur;
    if (given < 5 || t < me.still) return;
    const sizes = [want.height, ...LINES.filter(n => n < want.height * .9)], floor = Math.min(50, want.fps * .8), most = cost ? 920 / cost : 1000, at = to => most * Math.pow(sizes[me.step] / sizes[to], 1.5);
    const span = t - old[0], busy = cost * frames > span * .8, enough = Math.min(floor * 1.15, given * 1250 / span);
    const slow = busy && most < floor, short = !busy && given > 9 && frames < given * .8;
    let to = me.step;
    if (slow || short || blur > 192) {
      to++;
      if (slow) while (to < sizes.length - 1 && at(to) < floor) to++;
      if (short) while (to < sizes.length - 1 && Math.pow(sizes[to] / sizes[me.step], 1.5) > frames / given) to++;
      if (t - me.raised < 8000) me.wary = Math.min(30000, me.wary * 2);
      me.calm = 0;
    } else if (blur < 130 && me.step && at(me.step - 1) > enough) {
      me.calm = me.calm || t;
      if (blur < 75 || t - me.calm > me.wary) { to -= blur < 75 && me.step > 1 && at(me.step - 2) > enough ? 2 : 1; me.raised = t; me.calm = 0; }
    } else me.calm = 0;
    to = Math.max(0, Math.min(sizes.length - 1, to));
    const can = Math.max(floor, Math.min(1000, at(to) * 1.3));
    if (Math.abs(can - me.can) > me.can * .06) tell("pace", Math.round(me.can = can));
    if (busy && Math.abs(can - me.fed) > me.fed * .35) note("frames: feeding " + Math.round(me.fed = can) + " a second, one takes " + cost.toFixed(1) + " ms");
    if (to === me.step) return;
    note("size: " + sizes[me.step] + " to " + sizes[to] + " lines, " + (to < me.step ? "there's room again" : slow ? "the encoder only manages " + Math.round(most) + " a second" : short ? "only " + frames + " of " + given + " pictures got made" : "quality " + Math.round(blur)));
    me.step = to;
    me.still = t + 1200;
    me.seen = null;
    me.scale = want.height / sizes[to];
  }

  async function pace() {
    const now = line, t = performance.now();
    if (!now || !want || now.pc.connectionState !== "connected") return;
    if (now.fast.readyState === "open" && now.fast.bufferedAmount < 4096) {
      const at = t.toFixed(1);
      now.asked = [...now.asked.slice(-99), +at];
      now.fast.send("~p" + at);
    }
    const all = await now.pc.getStats();
    if (line !== now || !want) return;
    let way = {}, out = null, back = null;
    all.forEach(s => {
      if (s.type === "transport") way = s;
      else if (s.type === "outbound-rtp" && s.kind === "video") out = s;
      else if (s.type === "remote-inbound-rtp" && s.kind === "video") back = s;
    });
    const pair = all.get(way.selectedCandidatePairId);
    if (!pair) return;
    const me = now.pace = now.pace || { rate: START, wall: 0, wallAt: 0, hold: 0, drain: 0, grown: 0, marks: [], hits: 0, voice: 256, step: 0, scale: 1, still: t + 1500, raised: 0, wary: 3000, calm: 0, seen: null, blur: 0, can: 0, fed: 0, told: 0 };
    me.marks = [...me.marks.slice(-59), [t, pair.bytesSent]];
    const [from, sent] = me.marks[Math.max(0, me.marks.length - 4)], flow = t > from ? (pair.bytesSent - sent) * 8 / (t - from) : 0, fresh = back && back.timestamp !== me.told;
    if (back) me.told = back.timestamp;
    me.wait = queued(now, t);
    if (now.plain) me.rate = Math.max(LEAST, Math.min(want.kbps, (pair.availableOutgoingBitrate || START * 1000) * .0015));
    else if (steer(me, t, fresh ? back.fractionLost : 0, flow, me.wait, passed(now, me, t)) >= 25) now.trips = now.trips.filter(x => t - x[0] < 320);
    const rate = me.rate, voice = VOICES.find(v => rate >= v[0] * (v[1] > me.voice ? 1.3 : 1))[1];
    me.voice = voice;
    now.gap = now.silent > 200 || me.wait > 400 ? Infinity : rate < 3000 ? 15500 : 0;
    if (out) soften(me, t, out);
    await limit(now, "audio", voice, 1);
    await limit(now, "video", Math.max(100, Math.round((me.drain ? me.rate / 2 : me.rate) - voice - 48)), me.scale);
  }

  async function limit(now, kind, kbps, scale) {
    const sender = now.pc.getSenders().find(s => s.track && s.track.kind === kind), p = sender && sender.getParameters(), e = p && p.encodings[0];
    if (!e || (Math.abs(e.maxBitrate / 1000 - kbps) < kbps * .02 && Math.abs((e.scaleResolutionDownBy || 1) - scale) < .001)) return;
    e.maxBitrate = kbps * 1000;
    if (kind === "video") e.scaleResolutionDownBy = scale;
    await sender.setParameters(p);
  }
  let pacing = false;
  setInterval(() => {
    if (pacing || !want) return;
    pacing = true;
    pace().catch(() => { }).then(() => { pacing = false; });
  }, 100);

  let going = 0, hot = null;
  function show(head, detail, ping, frames, way, actions) {
    clearTimeout(going);
    const fresh = bar.hidden || bar.classList.contains("going") || $("head").textContent !== head;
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
    line(id, plain) { later(() => offer(+id, plain === "1")); },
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
