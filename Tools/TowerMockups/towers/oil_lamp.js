/* PROTOTYPE - NOT FOR PRODUCTION
 * Oil Lamp Tower (Tháp Dầu Đèn) — v1 mockup for review (2026-12-02). Replaces the Solvent Sprayer.
 * Spec: design/quick-specs/new-towers-oil-sniper-2026-12-02.md (section 1, "Art").
 * ONE core body for all tiers: an octagonal plinth carrying an upright OIL TANK at the back-left, a
 * copper pipe to a swivel at the front-right where the Head (brass hand pump + lever + nozzle) sits,
 * and a hanging OIL LAMP on the tank's left side (the tower's name motif).
 * Tier ladder: wooden barrel with steel hoops on stone → riveted steel tank with copper bands, valve
 * wheel and vent → TWO oxblood tanks on a steel plinth, red valve, bigger lamp.
 * Family: amber oil seen through a vertical sight glass, brass + copper fittings, warm lamp glow.
 * No green (that was the solvent family).
 * Extra sheets (vfx_*) are drawn on the fx layer (no silhouette outline): glob in flight, puddle,
 * scorched puddle, ignition, burning puddle, "soaked" overlay, stun swirl.
 */
(function () {
  const P = G.P;
  const STONE = { hi: '#e2d8c3', mid: '#b9ac93', lo: '#7e7362' };
  const PLATE = { hi: '#9fb0c8', mid: '#62738f', lo: '#3a4660' };
  const OXBLOOD = { hi: '#c8705a', mid: '#8e3f33', lo: '#5a2427' };
  const OIL = { hi: '#ffe08a', mid: '#f0a832', lo: '#a8641c' };
  const ROT8 = Math.PI / 8;
  const R = s => { const x = Math.sin(s * 127.1 + 311.7) * 43758.5453; return x - Math.floor(x); };
  const GY = 80, CX = 64;
  const PR = [22, 26, 30], PH = [4, 5, 4];
  // swivel (head seat) top, per tier, in base-cell coords
  const SEAT = [[72, GY - 8], [73, GY - 10], [75, GY - 10]];

  const TW = {
    id: 'oil_lamp', folder: 'OilLamp', head: true,
    headPos: SEAT.map(([x, y]) => [x, y - 6]),
    foot: [{ r: 28, h: 34 }, { r: 32, h: 40 }, { r: 36, h: 44 }],
    debrisCols: ['#a8713c', '#f0a832', '#8e3f33', '#5d6a80'],
    sheets: [
      { file: 'tower_oil_lamp_t0_base_idle.png', tier: 0, layer: 'base', anim: 'idle', frames: 2, fps: 2 },
      { file: 'tower_oil_lamp_t0_base_build.png', tier: 0, layer: 'base', anim: 'build', frames: 6, fps: 10 },
      { file: 'tower_oil_lamp_t0_base_destroy.png', tier: 0, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      { file: 'tower_oil_lamp_t1_base_upgrade.png', tier: 1, layer: 'base', anim: 'upgrade', frames: 6, fps: 10 },
      { file: 'tower_oil_lamp_t1_base_idle.png', tier: 1, layer: 'base', anim: 'idle', frames: 2, fps: 2 },
      { file: 'tower_oil_lamp_t1_base_destroy.png', tier: 1, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      { file: 'tower_oil_lamp_t2_base_upgrade.png', tier: 2, layer: 'base', anim: 'upgrade', frames: 6, fps: 10 },
      { file: 'tower_oil_lamp_t2_base_idle.png', tier: 2, layer: 'base', anim: 'idle', frames: 2, fps: 2 },
      { file: 'tower_oil_lamp_t2_base_destroy.png', tier: 2, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      // Head (pump + nozzle) shared by every tier
      { file: 'tower_oil_lamp_head_idle.png', tier: 0, layer: 'head', anim: 'idle', frames: 2, fps: 2 },
      { file: 'tower_oil_lamp_head_fire.png', tier: 0, layer: 'head', anim: 'fire', frames: 4, fps: 10 },
      // VFX (fx layer only). Puddle sheets are drawn at 128 px and scaled to the puddle radius in Unity.
      { file: 'vfx_oil_glob.png', tier: 0, layer: 'base', anim: 'vfx_glob', frames: 4, fps: 12 },
      { file: 'vfx_oil_puddle.png', tier: 0, layer: 'base', anim: 'vfx_puddle', frames: 4, fps: 4 },
      { file: 'vfx_oil_puddle_scorched.png', tier: 0, layer: 'base', anim: 'vfx_scorched', frames: 2, fps: 3 },
      { file: 'vfx_oil_ignite.png', tier: 0, layer: 'base', anim: 'vfx_ignite', frames: 4, fps: 12 },
      { file: 'vfx_oil_puddle_fire.png', tier: 0, layer: 'base', anim: 'vfx_fire', frames: 4, fps: 10 },
      { file: 'vfx_status_oil_soaked.png', tier: 0, layer: 'base', anim: 'vfx_soaked', frames: 2, fps: 4 },
      { file: 'vfx_status_stun.png', tier: 0, layer: 'base', anim: 'vfx_stun', frames: 4, fps: 8 },
    ],
    state(tier, anim, f) {
      if (anim.startsWith('vfx_')) return { vfx: anim.slice(4), f };
      if (anim === 'idle') return { lamp: true, flicker: f === 1, drip: f === 1, pump: 0 };
      // fire: lever down + glob out → lever down, spray → lever half → lever up
      return { lamp: true, pump: [1, 1, .5, 0][f], glob: f === 0, spray: f === 1 };
    },
    base(c, tier, s) { s = s || {}; if (s.vfx) return vfx(c, s.vfx, s.f || 0); body(c, tier, s); },
    head(c, tier, s, dir) { pump(c, s || {}, G.dir(dir)); },
    rubble(c, tier) {
      A.heap(c, [26, 30, 34][tier], [[['#6b4224', '#a8713c'], ['#7e7362', '#b9ac93']], [['#3a4258', '#5d6a80'], ['#86512a', '#cc823f']], [['#5a2427', '#8e3f33'], ['#3a4660', '#62738f']]][tier]);
      // a toppled lamp and a dark oil stain stay visible in the heap
      c.fillStyle = 'rgba(90,50,20,.55)'; c.beginPath(); c.ellipse(74, GY + 5, 13, 4.5, 0, 0, 7); c.fill();
      c.fillStyle = '#93672a'; c.fillRect(52, GY - 2, 6, 4); c.fillStyle = '#ffe39a'; c.fillRect(52, GY - 2, 6, 1.5);
    },
  };

  /* ---------- base ---------- */
  function hoop(c, cx, y, rx, col, w) {
    c.beginPath(); c.ellipse(cx, y, rx + .6, (rx + .6) * G.K, 0, .05, Math.PI - .05);
    c.lineWidth = (w || 2.4) + 2; c.strokeStyle = G.OUT; c.stroke();
    c.lineWidth = w || 2.4; c.strokeStyle = G.tones(col).mid; c.stroke();
    c.lineWidth = 1; c.strokeStyle = G.tones(col).hi; c.beginPath(); c.ellipse(cx, y - .6, rx + .6, (rx + .6) * G.K, 0, .6, Math.PI - .6); c.stroke();
  }
  function sight(c, x, y, h, level) {
    // vertical sight glass showing the amber oil
    c.beginPath(); c.rect(x - 2, y - h, 4, h); c.fillStyle = '#2b2233'; c.fill();
    const lv = h * level; const g = c.createLinearGradient(0, y - lv, 0, y); g.addColorStop(0, OIL.hi); g.addColorStop(1, OIL.lo);
    c.fillStyle = g; c.fillRect(x - 2, y - lv, 4, lv);
    c.fillStyle = 'rgba(255,255,255,.7)'; c.fillRect(x - 1.4, y - h + 1, 1, h - 2);
    c.beginPath(); c.rect(x - 2, y - h, 4, h); G.stroke(c, 1.1);
    G.ell(c, x, y - h - 1, 2.6, 1.4, P.brass.mid, 1); G.ell(c, x, y + 1, 2.6, 1.4, P.brass.mid, 1);
  }
  function tank(c, t, tx, ty, rx, h, col, opt) {
    opt = opt || {};
    G.cyl(c, tx, ty, rx, h, col, { mat: t === 0 ? 'wood' : 'paint', ribs: t === 0 ? 6 : 0, top: t === 0 ? G.P.wood.hi : null });
    if (t === 0) { [.18, .82].forEach(k => hoop(c, tx, ty - h * k, rx, P.steel)); }
    else {
      // domed lid + filler cap
      G.dome(c, tx, ty - h, rx, rx * .45, col, { mat: 'paint' });
      G.cyl(c, tx - 2, ty - h - rx * .3, 2.6, 3, P.brass, { mat: 'metal' });
      [.12, .5, .88].forEach(k => hoop(c, tx, ty - h * k, rx, t === 1 ? P.copper : P.brass, 2.2));
      G.rivets(c, tx - rx + 3, ty - h * .3, tx - rx + 3, ty - h * .7, 3);
    }
    if (opt.glass !== false) sight(c, tx + rx * .35, ty - 3, h * .62, opt.level == null ? .7 : opt.level);
  }
  function lamp(c, x, y, s, big) {
    // bracket arm, hook, little cage lantern with a warm flame
    G.bar(c, x + 7, y - 2, x, y - 2, 1.6, P.steel); G.bar(c, x, y - 2, x, y + 1, 1, P.steel);
    const w = big ? 4.2 : 3.4, h = big ? 7 : 5.6, ly = y + 2;
    G.ell(c, x, ly, w, w * .5, P.brass.mid, 1);
    c.beginPath(); c.rect(x - w + .8, ly, (w - .8) * 2, h); c.fillStyle = G.rgba(s.lamp ? '#ffcf6a' : '#6b5a4a', .85); c.fill(); G.stroke(c, 1);
    G.wire(c, [[x, ly], [x, ly + h]], G.OUT, .8);
    G.ell(c, x, ly + h, w + .4, (w + .4) * .5, P.brass.lo, 1);
    if (s.lamp) {
      G.fx(c, o => { G.halo(o, x, ly + h / 2, big ? 13 : 10, '#ffb040'); });
      const fh = s.flicker ? 2.6 : 3.2;
      c.beginPath(); c.moveTo(x - 1.2, ly + h - 1); c.quadraticCurveTo(x - 1, ly + h - fh, x, ly + h - fh - 1); c.quadraticCurveTo(x + 1, ly + h - fh, x + 1.2, ly + h - 1); c.closePath(); c.fillStyle = '#fff1b0'; c.fill();
    }
  }
  function valve(c, x, y, r, col) {
    G.bar(c, x, y + 4, x, y, 1.6, P.steel);
    c.beginPath(); c.ellipse(x, y, r, r * .55, 0, 0, 7); c.lineWidth = 4; c.strokeStyle = G.OUT; c.stroke(); c.lineWidth = 2.2; c.strokeStyle = col; c.stroke();
    G.wire(c, [[x - r, y], [x + r, y]], G.OUT, 1.2); G.wire(c, [[x, y - r * .55], [x, y + r * .55]], G.OUT, 1.2);
    G.ell(c, x, y, 1.3, 1, P.brass.mid, .8);
  }
  function can(c, x, gy, col) {
    G.cyl(c, x, gy, 3.4, 6, col, { mat: 'paint' });
    G.bar(c, x - 1, gy - 6.5, x + 2, gy - 8.5, 1.2, P.steel);
    c.fillStyle = OIL.mid; c.fillRect(x - 2.6, gy - 4, 5.2, 1.6);
  }

  function body(c, t, s) {
    const cx = CX, gy = GY;
    G.ground(c, cx, gy, PR[t] + 7, { tufts: 2, pebbles: 7 });
    // a small oil stain on the ground (fx-free: it sits under the body, inside the dirt skirt)
    c.fillStyle = 'rgba(122,74,34,.45)'; c.beginPath(); c.ellipse(cx + 16, gy + 9, 9, 3, 0, 0, 7); c.fill();
    let top = gy;
    if (t === 2) { G.prism(c, cx, gy, PR[t] + 4, 3, 8, PLATE, { rot: ROT8, stripes: true, mat: 'metal' }); top -= 3; }
    G.prism(c, cx, top, PR[t], PH[t], 8, t === 2 ? PLATE : STONE, { rot: ROT8, mat: t === 2 ? 'metal' : 'concrete', chipped: t === 0 });
    top -= PH[t];
    if (t === 1) G.rivets(c, cx - PR[t] + 6, gy - 2, cx + PR[t] - 6, gy - 2, 6);

    // tanks (back-left; t2 a second one back-right)
    if (t === 2) tank(c, 2, cx + 9, top - 8, 9, 22, OXBLOOD, { level: .45 });
    const tx = cx - 7, ty = top - 3;
    const rx = [12, 13, 13][t], th = [22, 26, 30][t];
    tank(c, t, tx, ty, rx, th, t === 0 ? P.wood : t === 1 ? P.steel : OXBLOOD, { level: .72 });

    // vent (t1) / twin vents (t2)
    if (t >= 1) {
      const vx = tx + 4, vy = ty - th - 4;
      G.bar(c, vx, vy, vx, vy - 9, 2.6, P.copper); G.bar(c, vx, vy - 9, vx + 5, vy - 11, 2.6, P.copper);
      G.puff(c, vx + 7, vy - 13, 2.4, .55, '#e8dfd2');
    }
    // copper pipe from the tank to the head swivel
    const [sx, sy] = SEAT[t];
    G.hose(c, [[tx + rx - 2, ty - 6], [tx + rx + 6, ty - 3], [sx - 3, sy + 3]], 2.6, P.copper);
    if (t >= 1) valve(c, tx + rx + 4, ty - 10, 3.4, t === 2 ? '#e2412f' : P.brass.mid);
    // swivel seat for the head
    G.cyl(c, sx, sy + 4, 6, 4, t === 2 ? PLATE : P.steel, { mat: 'metal' });
    // the lamp hangs from the tank's left side
    lamp(c, tx - rx - 3, ty - th * .75, s, t === 2);
    if (t === 2) lamp(c, cx + 22, top - 18, { ...s, flicker: !s.flicker }, false);

    // props: oil cans front-left, more per tier
    can(c, cx - PR[t] + 2, gy + 7, P.paintRust);
    if (t >= 1) can(c, cx - PR[t] + 9, gy + 10, P.paintOlive);
    if (t === 2) G.box(c, cx + PR[t] - 12, gy + 10, 10, 8, 6, P.wood, { mat: 'wood' });
  }

  /* ---------- head: brass hand pump + lever + nozzle ---------- */
  function pump(c, s, d) {
    const x = 64, y = 70;
    const ang = Math.atan2(d.sy - .32, d.sx);           // nozzle mouth tilted ~20° up
    const L = 10 + 7 * d.fs, nx = x + Math.cos(ang) * 3, ny = y - 9 + Math.sin(ang) * 3;
    const nozzle = () => {
      const tip = G.tube(c, nx, ny, ang, L, 1.9, P.copper, { bands: [L * .35], band: P.brass, bandW: 2.4 });
      // flared mouth
      G.ell(c, tip[0], tip[1], 2.4, 2.8, P.brass.mid, 1.1); G.ell(c, tip[0] + Math.cos(ang) * .4, tip[1], 1.2, 1.6, '#2b2233', 0);
      if (s.drip) G.fx(c, o => { G.ell(o, tip[0], tip[1] + 4, 1.2, 1.7, OIL.mid, 1); });
      if (s.glob) G.fx(c, o => glob(o, tip[0] + Math.cos(ang) * 4, tip[1] + Math.sin(ang) * 4, 3.6, 0));
      if (s.spray) G.fx(c, o => { for (let i = 0; i < 5; i++) G.ell(o, tip[0] + Math.cos(ang) * (4 + i * 2.6), tip[1] + Math.sin(ang) * (4 + i * 2.6) + (R(i) - .5) * 2, 1.3 - i * .15, 1.1 - i * .12, i % 2 ? OIL.hi : OIL.mid, .8); });
    };
    const lever = () => {
      // lever on the gun's left side; s.pump 0 = up, 1 = pushed down
      const px = x + d.lx * 4, py = y - 15 + d.ly * 4;
      const ex = px - Math.cos(ang) * 6 + d.lx * 2, ey = py - 8 + s.pump * 11;
      G.bar(c, x, y - 13, px, py, 1.6, P.steel);
      G.bar(c, px, py, ex, ey, 2, P.steelLight);
      G.ell(c, ex, ey, 2.2, 1.8, '#3a2f50', 1);
    };
    const backFacing = d.dy < -.2;
    if (backFacing) nozzle();
    // pump cylinder on a little round plate
    G.cyl(c, x, y, 7, 2.4, P.steel, { mat: 'metal' });
    G.cyl(c, x, y - 2.4, 4.6, 10, P.brass, { mat: 'metal', ribs: 4 });
    G.dome(c, x, y - 12.4, 4.6, 2.4, P.brass);
    if (!backFacing) nozzle();
    lever();
  }

  /* ---------- VFX (fx layer) ---------- */
  function glob(o, x, y, r, f) {
    const w = [1, 1.12, .92, 1.05][f % 4], h = [1, .88, 1.1, .95][f % 4];
    o.beginPath(); o.ellipse(x, y, r * w, r * h, f * .4, 0, 7);
    const g = o.createRadialGradient(x - r * .4, y - r * .45, r * .1, x, y, r * 1.1); g.addColorStop(0, '#fff6d0'); g.addColorStop(.35, OIL.hi); g.addColorStop(.8, OIL.mid); g.addColorStop(1, OIL.lo);
    o.fillStyle = g; o.fill(); o.lineWidth = 1.2; o.strokeStyle = G.OUT; o.stroke();
    G.ell(o, x - r * .35, y - r * .4, r * .28, r * .2, '#ffffff', 0);
  }
  // smooth, lobed puddle outline (quadratic curves through the midpoints of a jittered ring)
  function blob(o, x, y, rx, seed) {
    const n = 12, pts = [];
    for (let i = 0; i < n; i++) { const a = i / n * Math.PI * 2, k = .84 + R(i + seed) * .22; pts.push([x + Math.cos(a) * rx * k, y + Math.sin(a) * rx * k * G.K]); }
    const mid = i => { const p = pts[i % n], q = pts[(i + 1) % n]; return [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2]; };
    o.beginPath(); o.moveTo(...mid(n - 1));
    for (let i = 0; i < n; i++) { const m = mid(i); o.quadraticCurveTo(pts[i][0], pts[i][1], m[0], m[1]); }
    o.closePath();
  }
  function puddle(o, f, scorched) {
    const x = 64, y = 70, rx = 50;
    // outer soak ring
    blob(o, x + 1, y + 2, rx + 5, 3); o.fillStyle = scorched ? 'rgba(40,28,30,.28)' : 'rgba(122,74,34,.28)'; o.fill();
    blob(o, x, y, rx, 3);
    const g = o.createLinearGradient(x - rx, y - rx * G.K, x + rx, y + rx * G.K);
    if (scorched) { g.addColorStop(0, '#6a4a3a'); g.addColorStop(.5, '#4a3230'); g.addColorStop(1, '#2e2026'); }
    else { g.addColorStop(0, '#ffd27a'); g.addColorStop(.45, '#e09a36'); g.addColorStop(1, '#9a5a20'); }
    o.fillStyle = g; o.globalAlpha = .88; o.fill(); o.globalAlpha = 1;
    blob(o, x, y, rx, 3); o.lineWidth = 1.4; o.strokeStyle = 'rgba(44,34,64,.6)'; o.stroke();
    if (!scorched) {
      // glossy sheen: a soft rainbow-ish streak + moving glints (the oil reads as wet and slick)
      o.save(); blob(o, x, y, rx, 3); o.clip();
      o.lineCap = 'round';
      [[-20, -10, 26, '#fff4d0', .55], [6, 4, 18, '#ffe6a0', .45], [-4, 12, 12, '#c9b6ff', .25]].forEach(([dx, dy, l, col, a]) => { o.strokeStyle = G.rgba(col, a); o.lineWidth = 3; o.beginPath(); o.moveTo(x + dx, y + dy); o.quadraticCurveTo(x + dx + l * .5, y + dy - 4, x + dx + l, y + dy - 1); o.stroke(); });
      const gx = x - 26 + f * 14;
      G.ell(o, gx, y - 8 + (f % 2), 2.2, 1.4, '#ffffff', 0); G.ell(o, gx + 18, y + 10 - (f % 2), 1.4, 1, '#fffbe8', 0);
      o.restore();
      // a couple of bubbles on the rim
      [[x + 30, y + 14], [x - 34, y + 6]].forEach(([bx, by], i) => { if ((f + i) % 2) G.ell(o, bx, by, 1.6, 1.3, OIL.hi, .8); });
    } else {
      // charred cracks + a thin smoke wisp
      o.save(); blob(o, x, y, rx, 3); o.clip(); o.strokeStyle = 'rgba(20,14,20,.6)'; o.lineWidth = 1;
      for (let i = 0; i < 6; i++) { let px = x + (R(i) - .5) * rx * 1.4, py = y + (R(i + 9) - .5) * rx * .8; o.beginPath(); o.moveTo(px, py); for (let k = 0; k < 4; k++) { px += (R(i * 5 + k) - .5) * 10; py += (R(i * 3 + k) - .5) * 5; o.lineTo(px, py); } o.stroke(); }
      o.restore();
      [[-14, 0], [12, -4]].forEach(([dx, dy], i) => { const rise = (f + i) % 2 ? 6 : 2; o.save(); o.globalAlpha = .55; G.ell(o, x + dx, y + dy - 10 - rise, 4, 3.4, '#cfc6c8', 1); G.ell(o, x + dx + 3, y + dy - 18 - rise, 3, 2.6, '#ddd6d8', 1); o.restore(); });
    }
  }
  function flames(o, x, y, rx, f, k, seed) {
    // k = 0..1 spread from the touch point (left) across the puddle
    // back-to-front so nearer tongues overlap farther ones
    const T = [];
    for (let i = 0; i < 12; i++) {
      const u = (i + .5) / 12 + (R(i + seed) - .5) * .06, v = R(i + seed + 5) - .5;
      if (u > k + .02) continue;
      T.push([x - rx * .82 + u * rx * 1.64, y + v * rx * .8 * G.K, i]);
    }
    T.sort((a, b) => a[1] - b[1]).forEach(([bx, by, i]) => {
      const grow = Math.min(1, (k - (bx - (x - rx * .82)) / (rx * 1.64)) * 4 + .35);
      const h = (16 + R(i * 3 + f * 7 + seed) * 14) * grow, w = 6 + R(i + 2) * 3, sway = (R(i + f * 5) - .5) * 6;
      o.beginPath(); o.moveTo(bx - w, by); o.bezierCurveTo(bx - w, by - h * .45, bx - w * .2 + sway, by - h * .6, bx + sway, by - h); o.bezierCurveTo(bx + w * .4 + sway, by - h * .55, bx + w, by - h * .4, bx + w, by); o.closePath();
      o.fillStyle = '#e8492a'; o.fill(); o.lineWidth = 1.3; o.strokeStyle = G.OUT; o.stroke();
      o.beginPath(); o.moveTo(bx - w * .6, by); o.bezierCurveTo(bx - w * .6, by - h * .35, bx + sway * .5, by - h * .45, bx + sway * .6, by - h * .72); o.bezierCurveTo(bx + w * .5, by - h * .4, bx + w * .6, by - h * .3, bx + w * .6, by); o.closePath(); o.fillStyle = '#ff9a3a'; o.fill();
      o.beginPath(); o.ellipse(bx + sway * .2, by - h * .2, w * .32, h * .2, 0, 0, 7); o.fillStyle = '#ffe9a0'; o.fill();
    });
  }
  function vfx(c, kind, f) {
    G.fx(c, o => {
      if (kind === 'glob') { glob(o, 64, 64, 9, f); for (let i = 1; i <= 3; i++) G.ell(o, 64 - i * 6 - f, 64 + i * 2, 2.4 - i * .5, 2 - i * .4, OIL.mid, .8); }
      if (kind === 'puddle') puddle(o, f, false);
      if (kind === 'scorched') puddle(o, f, true);
      if (kind === 'ignite') {
        puddle(o, 0, false);
        const k = [.15, .45, .75, 1][f];
        // the fire front runs from the touch point (left edge) across the puddle
        o.save(); blob(o, 64, 70, 50, 3); o.clip();
        const fx0 = 14 + 100 * k, gr = o.createLinearGradient(fx0 - 30, 0, fx0 + 6, 0); gr.addColorStop(0, 'rgba(255,110,40,.5)'); gr.addColorStop(1, 'rgba(255,110,40,0)');
        o.fillStyle = gr; o.fillRect(0, 0, fx0 + 6, 128); o.restore();
        flames(o, 64, 70, 50, f, k, 2);
        if (f === 0) { o.beginPath(); o.arc(18, 70, 6, 0, 7); o.fillStyle = '#fff1b0'; o.fill(); o.strokeStyle = G.OUT; o.lineWidth = 1.2; o.stroke(); }
      }
      if (kind === 'fire') { puddle(o, f, false); o.save(); blob(o, 64, 70, 50, 3); o.clip(); o.fillStyle = 'rgba(255,110,40,.4)'; o.fillRect(0, 0, 128, 128); o.restore(); flames(o, 64, 70, 50, f, 1, 2 + f * 3); }
      if (kind === 'soaked') {
        // drawn over a wax body: glossy streaks + falling drops (centre of the cell = the wax)
        o.lineCap = 'round'; [[-8, -14, 10], [4, -6, 12], [-2, 6, 8]].forEach(([dx, dy, l]) => { o.strokeStyle = G.rgba(OIL.mid, .8); o.lineWidth = 3.2; o.beginPath(); o.moveTo(64 + dx, 64 + dy); o.lineTo(64 + dx + 2, 64 + dy + l); o.stroke(); o.strokeStyle = G.rgba('#fff4d0', .8); o.lineWidth = 1; o.beginPath(); o.moveTo(64 + dx - .6, 64 + dy + 1); o.lineTo(64 + dx + 1, 64 + dy + l * .6); o.stroke(); });
        [[-6, 22], [6, 18]].forEach(([dx, dy], i) => G.ell(o, 64 + dx, 64 + dy + ((f + i) % 2) * 5, 1.5, 2.1, OIL.mid, .8));
      }
      if (kind === 'stun') {
        // swirl over the head: three spinning oil drops/stars on a squashed ring
        o.beginPath(); o.ellipse(64, 44, 15, 5, 0, 0, 7); o.lineWidth = 1.2; o.strokeStyle = 'rgba(255,224,138,.7)'; o.stroke();
        for (let i = 0; i < 3; i++) {
          const a = f / 4 * Math.PI * 2 / 3 + i * Math.PI * 2 / 3, px = 64 + Math.cos(a) * 15, py = 44 + Math.sin(a) * 5, sz = Math.sin(a) > 0 ? 4.2 : 3;
          o.save(); o.translate(px, py); o.beginPath(); for (let k = 0; k < 10; k++) { const b = k / 10 * Math.PI * 2 - Math.PI / 2, rr = k % 2 ? sz * .45 : sz; o.lineTo(Math.cos(b) * rr, Math.sin(b) * rr); } o.closePath();
          o.fillStyle = i === 0 ? '#ffe08a' : i === 1 ? '#f0a832' : '#fff4d0'; o.fill(); o.lineWidth = 1; o.strokeStyle = G.OUT; o.stroke(); o.restore();
        }
      }
    });
  }

  /* ---------- signature destroy: the oil goes up ---------- */
  window.DESTROY_FX = window.DESTROY_FX || {};
  window.DESTROY_FX.oil_lamp = {
    color: '#ffd9a0', smoke: '#6f6470', debris: ['#a8713c', '#f0a832', '#8e3f33'],
    fx(c, t, f, n, ft) {
      const y = GY - ft.h * .6;
      G.fx(c, o => {
        const ball = (x, yy, r) => [[1, '#b23d1f'], [.75, '#ef5b31'], [.5, '#ffb04a'], [.28, '#fff1b0']].forEach(([k, col], i) => { o.beginPath(); o.arc(x + (i % 2 ? 2 : -2), Math.max(r * k + 3, yy - i * 2), r * k, 0, 7); o.fillStyle = col; o.fill(); });
        if (f === 1) ball(CX - 6, y, 9);
        if (f === 2) ball(CX - 4, y - 6, 15 + t * 2);
        if (f === 3) ball(CX, y - 14, 12 + t * 2);
        if (f >= 3) { o.save(); o.translate(10, 22); o.scale(.85, .85); flames(o, 64, 70, 34, f, 1, 4 + f); o.restore(); }
      });
    },
  };

  TOWERS.oil_lamp = TW;
})();
