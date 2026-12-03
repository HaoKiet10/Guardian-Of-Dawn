/* PROTOTYPE - NOT FOR PRODUCTION
 * Sniper Nest (Tổ bắn tỉa) — v5 (2026-12-03), drawn from the approved Flow concept "bản 2"
 * (Assets/Art/_ArtDirection/tower_raw/sniper_nest_concept.png) in the shared mockup style, so it reads
 * like the Machine Gun / Flamethrower family (same outline, palette, ground skirt, build / upgrade /
 * destroy beats). Spec: design/quick-specs/new-towers-oil-sniper-2026-12-02.md.
 *
 * ONE body for all tiers: a square lookout platform on four legs over stone footings, X braces, a
 * ladder on the front-right face, sandbags round the deck. Tier ladder: log legs + plank deck →
 * steel-banded legs + lean-to canvas sunshade → riveted steel legs, hazard-striped armoured deck with
 * low armour walls and an antenna. Deck height 22 / 26 / 30 px above the ground.
 *
 * Head layer = the standing gunner(s) aiming a long scoped rifle (tier 2: BLUE + RED gunners side by
 * side, firing in turn). The game puts every tier's head at ONE offset (TowerCatalog headOffset), so
 * head() moves the gunners by the deck-height difference to tier 1: headPos is the same for every tier.
 * Head sheets per tier: _t<N>_head_idle (2 frames), _t<N>_head_fire (8 frames per shot, played once per shot;
 * tier 2 holds 16: the blue gunner's shot, then the red one's).
 */
(function () {
  const P = G.P;
  const STONE = { hi: '#e2d8c3', mid: '#b9ac93', lo: '#7e7362' };
  const PLATE = { hi: '#c3ccda', mid: '#8794a8', lo: '#525d72' };
  const at = (arr, f) => arr[Math.min(f, arr.length - 1)];
  const lerp = (p, q, t) => [p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t];

  const DH = [22, 26, 30];               // deck surface above the ground
  const DR = [19, 21, 25];               // deck half-diagonal (diamond)
  const GYS = [81, 82, 83];              // ground y per tier
  const FY = 86;                         // gunner's feet in the head cell (rifle line ~ cell centre)
  const GK = 1.45;                       // gunner drawn 45% bigger, like the Machine Gun's heads
  const HEAD_Y = 80 - (DH[1] + FY - 64); // head cell centre in base coords (same for all tiers)
  const TEAM = { blue: '#3d8bff', red: '#e2412f' };

  /* diamond deck corners: E, S, W, N (screen right, front, left, back) */
  const corners = (cx, y, r) => [[cx + r, y], [cx, y + r * G.K], [cx - r, y], [cx, y - r * G.K]];

  const TW = {
    id: 'sniper_nest', folder: 'SniperNest', head: true,
    headPos: [0, 1, 2].map(() => [64, HEAD_Y]),
    foot: [{ r: 30, h: 50 }, { r: 33, h: 60 }, { r: 38, h: 66 }],
    debrisCols: ['#a8713c', '#6b4224', '#d9c38f', '#5d6a80'],
    sheets: [
      { file: 'tower_sniper_nest_t0_base_idle.png', tier: 0, layer: 'base', anim: 'idle', frames: 2, fps: 3 },
      { file: 'tower_sniper_nest_t0_base_build.png', tier: 0, layer: 'base', anim: 'build', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t0_base_destroy.png', tier: 0, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t0_head_idle.png', tier: 0, layer: 'head', anim: 'idle', frames: 2, fps: 3 },
      { file: 'tower_sniper_nest_t0_head_fire.png', tier: 0, layer: 'head', anim: 'fire', frames: 8, fps: 12 },
      { file: 'tower_sniper_nest_t1_base_upgrade.png', tier: 1, layer: 'base', anim: 'upgrade', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t1_base_idle.png', tier: 1, layer: 'base', anim: 'idle', frames: 2, fps: 3 },
      { file: 'tower_sniper_nest_t1_base_destroy.png', tier: 1, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t1_head_idle.png', tier: 1, layer: 'head', anim: 'idle', frames: 2, fps: 3 },
      { file: 'tower_sniper_nest_t1_head_fire.png', tier: 1, layer: 'head', anim: 'fire', frames: 8, fps: 12 },
      { file: 'tower_sniper_nest_t2_base_upgrade.png', tier: 2, layer: 'base', anim: 'upgrade', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t2_base_idle.png', tier: 2, layer: 'base', anim: 'idle', frames: 2, fps: 3 },
      { file: 'tower_sniper_nest_t2_base_destroy.png', tier: 2, layer: 'base', anim: 'destroy', frames: 6, fps: 10 },
      { file: 'tower_sniper_nest_t2_head_idle.png', tier: 2, layer: 'head', anim: 'idle', frames: 2, fps: 3 },
      // tier 2: 16 frames = the blue gunner's shot (0-7), then the red one's (8-15); the game plays one run per shot
      { file: 'tower_sniper_nest_t2_head_fire.png', tier: 2, layer: 'head', anim: 'fire', frames: 16, fps: 12 },
    ],

    /* Fire, 8 frames at 12 fps (0.67 s): steady aim → shot (flash, 2 px kick) → eased recoil → bolt
     * back (casing flies) → bolt home → settle → aim. Tier 2 takes turns: frames 0-7 the blue gunner
     * shoots while the red one holds his aim, frames 8-15 the other way round (TowerVisual plays one run
     * per shot, PierceVisual draws the matching blue / red round). */
    state(tier, anim, f) {
      if (anim === 'idle') return { lamp: f === 0, glint: f === 0, breath: f, flap: f };
      const shot = g => ({
        rec: at([0, 2, 1.5, 1, .6, .3, .1, 0], g), fl: at([0, 1, .45, 0, 0, 0, 0, 0], g),
        smoke: at([0, 0, .35, .7, 1, 0, 0, 0], g), bolt: at([0, 0, 0, 1, 2, 1, 0, 0], g),
        casing: at([0, 0, 0, 0, 1, 2, 0, 0], g), glint: g === 0 || g === 7,
      });
      if (tier === 2) return { lamp: true, flap: f % 2, a: f < 8 ? shot(f) : shot(0), b: f < 8 ? shot(0) : shot(f - 8) };
      return { lamp: true, flap: f % 2, a: shot(f), b: shot(0) };
    },

    base(c, tier, s) { body(c, tier, s || {}); },
    head(c, tier, s, dir) {
      s = s || {}; const d = G.dir(dir), dy = DH[1] - DH[tier];
      c.save(); c.translate(64, FY + dy); c.scale(GK, GK); c.translate(-64, -FY); thinLines(true);
      if (tier < 2) gunner(c, d, 0, gunState(s, 'a'), null);
      else {
        // blue on the gunner's left, red on the right; draw the farther one first
        const pair = [[8, 'blue', 'a'], [-8, 'red', 'b']].sort((p, q) => depth(d, 0, p[0]) - depth(d, 0, q[0]));
        pair.forEach(([w, team, k]) => gunner(c, d, w, gunState(s, k), team));
      }
      c.restore(); thinLines(false);
    },

    rubble(c, tier) {
      const plank = (x, y, r, l, col, w) => { c.save(); c.translate(x, y); c.rotate(r); c.fillStyle = col[0]; c.fillRect(-l / 2, -(w || 4) / 2, l, w || 4); c.fillStyle = col[1]; c.fillRect(-l / 2, -(w || 4) / 2, l, (w || 4) * .45); c.restore(); };
      const wood = ['#6b4224', '#a8713c'], steel = ['#3a4258', '#8794a8'], sand = ['#a8935e', '#e3cf98'];
      const cols = [[wood, ['#7e7362', '#b9ac93'], sand], [wood, steel, sand], [steel, ['#7e7362', '#b9ac93'], sand]][tier];
      A.heap(c, [28, 31, 36][tier], cols);
      plank(54, 77, -.45, [24, 26, 28][tier], tier === 2 ? steel : wood, 5);
      plank(74, 79, .35, 20, tier === 2 ? steel : wood, 4);
      // the fallen ladder
      c.save(); c.translate(68, 84); c.rotate(-.12); c.fillStyle = tier === 0 ? wood[0] : steel[0]; c.fillRect(-12, -3, 24, 1.6); c.fillRect(-12, 1.6, 24, 1.6); for (let x = -10; x <= 10; x += 4) c.fillRect(x, -3, 1.3, 6); c.restore();
      if (tier === 1) plank(60, 70, .2, 16, ['#a99a78', '#efe3c2'], 6);
    },
  };

  const depth = (d, u, w) => d.dy * u - d.dx * w;
  /* The gunner is drawn scaled up, but its inner lines must stay as thin as the rest of the roster's:
   * while it draws, strokes and bar outlines are divided by the scale (a little more, so the small
   * figure does not drown in outline). */
  const LINE = GK * 1.25, ORIG = { stroke: G.stroke, bar: G.bar };
  function thinLines(on) {
    if (!on) { G.stroke = ORIG.stroke; G.bar = ORIG.bar; return; }
    G.stroke = (c, w) => ORIG.stroke(c, (w || G.INNER) / LINE);
    G.bar = (c, x1, y1, x2, y2, w, col) => {
      const T = G.tones(col); c.lineCap = 'round';
      c.beginPath(); c.moveTo(x1, y1); c.lineTo(x2, y2); c.lineWidth = w + 2.4 / LINE; c.strokeStyle = G.OUT; c.stroke();
      c.lineWidth = w; c.strokeStyle = T.mid; c.stroke();
      if (w >= 2.5) { c.lineWidth = Math.max(.7, w * .32); c.strokeStyle = T.hi; const o = -w * .22; c.beginPath(); c.moveTo(x1 + o, y1 + o); c.lineTo(x2 + o, y2 + o); c.stroke(); }
    };
  }
  const gunState = (s, k) => (s[k] ? { ...s[k] } : { glint: s.glint, breath: s.breath || 0 });

  /* ================= BASE ================= */
  function leg(c, p, q, w, col) { G.bar(c, p[0], p[1], q[0], q[1], w, col); }
  function footing(c, x, y, t) {
    const w = [7, 8, 9][t];
    G.boxC(c, x, y + 1.5, w, w * .9, [3, 4, 4][t], t === 2 ? P.concrete : STONE, { mat: 'concrete' });
  }
  function band(c, x, y, w) { G.bar(c, x - w / 2 - .8, y, x + w / 2 + .8, y, 2.2, P.steel); G.rivets(c, x, y, x, y, 1); }
  function ladder(c, x0, y0, x1, y1, col, n) {
    const off = 4.2;
    G.bar(c, x0, y0, x1, y1, 1.6, col); G.bar(c, x0 + off, y0 + 1.5, x1 + off, y1 + 1.5, 1.6, col);
    for (let i = 1; i < n; i++) { const p = lerp([x0, y0], [x1, y1], i / n); G.wire(c, [[p[0] + .6, p[1] + .1], [p[0] + off - .6, p[1] + 1.4]], G.tones(col).hi, 1.2); }
  }
  function crate(c, x, gy, w, h, col) {
    G.box(c, x, gy, w, 8, h, col, { mat: col === P.wood ? 'wood' : 'metal' });
    G.wire(c, [[x + 1, gy - h / 2], [x + w - 1, gy - h / 2]], G.rgba(G.tones(col).lo, .9), 1);
  }

  function body(c, t, s) {
    const cx = 64, gy = GYS[t], r = DR[t], top = gy - DH[t], deckT = 3, deckBot = top + deckT;
    const lampOn = s.lamp !== false;
    G.ground(c, cx, gy, r + 11, { tufts: 3, pebbles: 7 });

    // legs: from footings (spread a little wider) to the deck corners
    const legCol = t === 0 ? P.wood : t === 1 ? P.woodDark : PLATE, legW = [4, 4.6, 5.6][t];
    const fr = r + 2, foot = corners(cx, gy, fr), head = corners(cx, deckBot, r - 2.5);
    const braceCol = t === 2 ? P.steel : P.woodDark;
    // back leg (N) + back braces first
    footing(c, foot[3][0], foot[3][1], t); leg(c, foot[3], head[3], legW, legCol);
    [[2, 3], [3, 0]].forEach(([i, j]) => {
      const a = lerp(foot[i], head[i], .12), b = lerp(foot[j], head[j], .92), a2 = lerp(foot[j], head[j], .12), b2 = lerp(foot[i], head[i], .92);
      G.bar(c, a[0], a[1], b[0], b[1], 1.6, braceCol); G.bar(c, a2[0], a2[1], b2[0], b2[1], 1.6, braceCol);
    });
    // side legs (W, E)
    [2, 0].forEach(i => { footing(c, foot[i][0], foot[i][1], t); leg(c, foot[i], head[i], legW, legCol); });
    // front braces (X on the front-left and front-right faces)
    [[2, 1], [1, 0]].forEach(([i, j]) => {
      const a = lerp(foot[i], head[i], .15), b = lerp(foot[j], head[j], .9), a2 = lerp(foot[j], head[j], .15), b2 = lerp(foot[i], head[i], .9);
      G.bar(c, a[0], a[1], b[0], b[1], t === 2 ? 2.6 : 2.2, braceCol); G.bar(c, a2[0], a2[1], b2[0], b2[1], t === 2 ? 2.6 : 2.2, braceCol);
      if (t === 2) { const m = lerp(a, b, .5); G.ell(c, m[0], m[1], 1.8, 1.6, P.steelLight.mid, 1); }
    });
    // front leg (S)
    footing(c, foot[1][0], foot[1][1], t); leg(c, foot[1], head[1], legW, legCol);
    // tier detail on the legs: steel bands (t1), rivet columns (t2)
    [0, 1, 2].forEach(i => {
      if (t === 1) [.22, .7].forEach(k => { const p = lerp(foot[i], head[i], k); band(c, p[0], p[1], legW); });
      if (t === 2) G.rivets(c, foot[i][0] - .8, foot[i][1] - 5, head[i][0] - .8, head[i][1] + 3, 4);
    });

    // the deck: plank diamond (t0), steel-rimmed planks (t1), hazard-striped armour (t2)
    const deckCol = t === 0 ? P.wood : t === 1 ? P.wood : PLATE;
    G.prism(c, cx, deckBot, r, deckT, 4, deckCol, { rot: 0, mat: t === 2 ? 'metal' : 'wood', stripes: t === 2, stripeStep: 6 });
    if (t < 2) {
      c.save(); c.beginPath(); corners(cx, top, r).forEach(([x, y], i) => i ? c.lineTo(x, y) : c.moveTo(x, y)); c.closePath(); c.clip();
      for (let i = -6; i <= 6; i++) G.wire(c, [[cx + i * 4.2 - 12, top - 12 * G.K], [cx + i * 4.2 + 12, top + 12 * G.K]], G.rgba(G.tones(P.wood).lo, .75), 1);
      c.restore();
    }
    if (t === 1) { const k = corners(cx, deckBot, r + .6); G.wire(c, [k[2], k[1], k[0]], G.OUT, 3.4); G.wire(c, [k[2], k[1], k[0]], G.tones(P.steel).mid, 1.6); }
    if (t === 2) { const k = corners(cx, top + 1.5, r - 1); G.rivets(c, k[2][0] + 3, k[2][1] + 3.5, k[1][0] - 2, k[1][1] + 1, 4); G.rivets(c, k[1][0] + 2, k[1][1] + 1, k[0][0] - 3, k[0][1] + 3.5, 4); }

    // sunshade poles behind the deck (t1): lean-to canvas over the back half, front edge high
    const K = corners(cx, top, r - 2);
    const shadeH = 40, sag = s.flap ? 1 : 0;
    if (t === 1) {
      [2, 3, 0].forEach(i => G.bar(c, K[i][0], K[i][1], K[i][0], K[i][1] - shadeH - (i === 3 ? 4 : 0), 1.6, P.woodDark));
    }
    // back cover: sandbags (t0, t1) or armour walls with sandbags (t2) round the back half of the deck
    if (t < 2) {
      G.bags(c, cx, top - 1, r - 4, 10, 'back', { w: 9, h: 5.5, jitter: true, phase: .3 });
    } else {
      [[2, 3], [3, 0]].forEach(([i, j]) => { const a = lerp(K[i], K[j], .06), b = lerp(K[i], K[j], .94); G.poly(c, [a, b, [b[0], b[1] - 7], [a[0], a[1] - 7]], PLATE, { mat: 'metal' }); G.rivets(c, a[0] + (b[0] - a[0]) * .15, a[1] + (b[1] - a[1]) * .15 - 5, a[0] + (b[0] - a[0]) * .85, a[1] + (b[1] - a[1]) * .85 - 5, 3); });
      G.bags(c, cx, top - 1, r - 6, 10, 'back', { w: 8, h: 5, jitter: true, phase: .3 });
      // antenna on the back-left corner, lamps on the back corners
      G.bar(c, K[2][0] + 3, K[2][1] - 6, K[2][0] + 3, K[2][1] - 26, 1.2, P.steelLight);
      G.lamp(c, K[2][0] + 3, K[2][1] - 27, P.amber, lampOn, 1.6);
      G.lamp(c, K[0][0] - 2, K[0][1] - 9, P.amber, lampOn, 1.9);
    }
    // front corners: small bag piles left and right, nothing in the middle (the gunner shows)
    const bagCol = P.sand;
    if (t < 2) { G.bag(c, K[2][0] + 4, K[2][1] + 1, bagCol, 9, 5.5, -.35); G.bag(c, K[0][0] - 4, K[0][1] + 1, bagCol, 9, 5.5, .35); }
    else { [[2, 1], [1, 0]].forEach(([i, j]) => { const a = lerp(K[i], K[j], .08), b = lerp(K[i], K[j], .3); G.poly(c, [a, b, [b[0], b[1] - 5], [a[0], a[1] - 5]], PLATE, { mat: 'metal' }); const a2 = lerp(K[j], K[i], .08), b2 = lerp(K[j], K[i], .3); if (j === 0) G.poly(c, [b2, a2, [a2[0], a2[1] - 5], [b2[0], b2[1] - 5]], PLATE, { mat: 'metal' }); }); }

    // canvas (t1), drawn last of the deck so it sits over the poles
    if (t === 1) {
      const L = [K[2][0], K[2][1] - shadeH], B = [K[3][0], K[3][1] - shadeH - 4], R = [K[0][0], K[0][1] - shadeH];
      const front = [cx, (L[1] + R[1]) / 2 + 2 + sag];
      G.poly(c, [L, B, R, [R[0] - 3, R[1] + 2], front, [L[0] + 3, L[1] + 2]], P.paintCream, { mat: 'cloth' });
      G.wire(c, [B, front], G.rgba(P.paintCream.lo, .9), 1);
      // the scalloped front hem
      for (let k = 0; k < 4; k++) { const p = lerp([L[0] + 3, L[1] + 2], front, k / 4), q = lerp(front, [R[0] - 3, R[1] + 2], k / 4); [p, q].forEach(([x, y]) => G.ell(c, x + 2.5, y + .6 + sag * .5, 2, 1.1, P.paintCream.mid, .9)); }
    }

    // amber lamp post by the ladder (motif), crate front-left, more props per tier
    ladder(c, foot[1][0] + 5, gy + 5, head[0][0] - 9, deckBot + 4, t === 0 ? P.wood : P.steel, [6, 7, 8][t]);
    crate(c, cx - r - 9, gy + 9, 11, [6, 7, 8][t], t === 2 ? P.steel : P.wood);
    G.bar(c, cx + r + 7, gy + 5, cx + r + 7, gy - 8, 1.5, P.steel); G.lamp(c, cx + r + 7, gy - 10, P.amber, lampOn, 2.3);
    if (t >= 1) G.bag(c, cx - r - 1, gy + 11, P.sand, 10, 6, .1);
    if (t === 2) crate(c, cx + r - 2, gy + 13, 10, 6, P.paintOlive);
  }

  /* ================= GUNNER (head layer) =================
   * Standing gunner, feet at (64, FY) + w across the facing. pt(d, u, w, z): u forward, w left, z up. */
  const FAT = { hi: '#b3c4dc', mid: '#8195b3', lo: '#55658a' };
  const VEST = { hi: '#939cb6', mid: '#646d88', lo: '#3f4560' };
  const CLOAK = { hi: '#ffffff', mid: '#eef2f5', lo: '#a9b6c8' };
  const STOCK = { hi: '#a9b38a', mid: '#7f8a62', lo: '#56603f' };
  const GUN = { hi: '#5a6274', mid: '#323845', lo: '#1e222c' };
  const SKIN = '#f0c9a0', GLOVE = '#3b3446', BOOT = '#2b2633', STRIPE = '#ff8a3d', VISOR = '#ffc94a';

  function flash(c, x, y, ang, k) {
    if (!k) return;
    G.fx(c, o => {
      o.save(); o.translate(x, y); o.rotate(ang); o.beginPath();
      [[0, -2.6], [5 * k, -1.8], [11 * k, 0], [5 * k, 1.8], [0, 2.6], [2.5 * k, 0]].forEach(([px, py], i) => i ? o.lineTo(px, py) : o.moveTo(px, py));
      o.closePath(); o.fillStyle = '#ffcf4a'; o.fill(); G.stroke(o, 1.1);
      G.ell(o, 2.2 * k, 0, 2.6 * k, 1.9 * k, '#fff4c8', 0);
      [-1, 1].forEach(sd => { o.beginPath(); o.moveTo(1, 0); o.lineTo(3 * k, sd * 4.5 * k); o.lineTo(4 * k, sd * 1.2); o.closePath(); o.fillStyle = '#ffcf4a'; o.fill(); });
      o.restore();
    });
  }

  function gunner(c, d, w0, s, team) {
    const rec = s.rec || 0;
    const fk = d.dy < 0 ? 1 + d.dy * .45 : 1;                       // N / NE: shorter forward reach
    const lift = s.breath ? .7 : 0;                                // idle breath: upper body rises
    const pt = (u, w, z) => [64 + d.dx * u + d.dy * (w + w0), FY + (d.dy * u - d.dx * (w + w0)) * G.K - z - (z > 8.6 ? lift : 0)];
    const W = (u, w, z) => pt(u * (u > 0 ? fk : 1), w, z);
    const L = .8 - rec * .35;                                        // lean into the rifle, pushed back by the kick
    const Z = 15;                          // shoulder / rifle height
    const parts = [];
    // cloak hanging down the back
    parts.push([depth(d, -3, 0), () => {
      const q = [pt(L - .8, 3.6, 16.5), pt(L - .8, -3.6, 16.5), pt(L - 3.8, -4.4, 5), pt(L - 4.3, 0, 4), pt(L - 3.8, 4.4, 5)];
      G.poly(c, q, CLOAK, { mat: 'cloth', w: 1.1 });
      G.wire(c, [pt(L - 2.2, 1.4, 14), pt(L - 3.6, 1.8, 6)], G.rgba(CLOAK.lo, .9), .9);
    }]);
    // legs: front foot forward, back foot behind (firing stance)
    const legs = [[2.6, 1.8], [-2.6, -1.8]];
    legs.forEach(([u, w]) => parts.push([depth(d, u * .5, w), () => {
      const h = pt(L * .4, w * .7, 8.5), f = pt(u, w, .8); G.bar(c, h[0], h[1], f[0], f[1], 3.4, FAT);
      const k = lerp(h, f, .5); G.ell(c, k[0], k[1], 1.4, 1.1, VEST.lo, .8);
      G.ell(c, f[0] + d.dx * .8, f[1] + .2, 2.1, 1.3, BOOT, 1);
    }]));
    // torso: fatigues, plate carrier, belt, cloak collar, team shoulder patch
    parts.push([0, () => {
      const [x, y] = pt(L, 0, 8); G.obox(c, x, y, 4.4, 6.8, 8.6, d.th, FAT, { mat: 'cloth' });
      const [vx, vy] = pt(L + .3, 0, 10); G.obox(c, vx, vy, 4.9, 6, 5.6, d.th, VEST, { mat: 'metal' });
      const [bx, by] = pt(L, 0, 9.2); G.obox(c, bx, by, 5, 7.2, 1.3, d.th, '#4a3f3a', { mat: 'none' });
      const [cx2, cy2] = pt(L - .4, 0, 16.6); G.ell(c, cx2, cy2, 4.2 * Math.max(.7, d.fs), 1.7, CLOAK.mid, 1);
      const [ax, ay] = pt(L, d.dy < 0 ? 3.4 : -3.4, 14.5); G.ell(c, ax, ay, 1.6, 1.3, team ? TEAM[team] : '#c9b48a', 1);
    }]);
    // head: face, helmet with centre stripe, amber visor up, ear cup; cheek on the stock while aiming
    parts.push([.2, () => {
      const hu = L * 1.2 + .6, [x, y] = pt(hu, 0, 18.4);
      G.dome(c, x, y, 5, 5.4, FAT);
      if (d.dy > -.3) {
        const [fx, fy] = pt(hu + 2.4, 0, 16.2); G.ell(c, fx, fy, 2.9 * Math.max(.6, d.fs), 2.4, SKIN, 1.1);
        const e = [pt(hu + 3.3, 1.1, 16.8), pt(hu + 3.3, -1.1, 16.8)];
        e.forEach(([a, b], i) => { if (d.dy > .2 || i === 1) { c.fillStyle = BOOT; c.fillRect(a - .5, b - .6, 1, 1.3); } });
      }
      const s0 = pt(hu + 4.4, 0, 20.2), s1 = pt(hu, 0, 24.2), s2 = pt(hu - 4.4, 0, 20.2);
      c.beginPath(); c.moveTo(...s0); c.quadraticCurveTo(s1[0], s1[1] - 1.2, s2[0], s2[1]); c.lineWidth = 3.8; c.strokeStyle = G.OUT; c.stroke(); c.lineWidth = 2.4; c.strokeStyle = team ? TEAM[team] : STRIPE; c.stroke();
      const [hx, hy] = pt(hu, d.dy < 0 ? 4.8 : -4.8, 18.4); G.ell(c, hx, hy, 1.3, 1.7, VEST.mid, .9);
      if (d.dy > -.8) { const [gx, gy2] = pt(hu + 3.3, 0, 21.4); G.ell(c, gx, gy2, 3.1 * Math.max(.5, d.fs), 1.3, VISOR, 1); }
    }]);
    // rifle on the right shoulder: butt at the shoulder, long barrel with brake, big scope
    const RW = -1.6, bu = -3.4 - rec, mu = 22 - rec;
    const R = k => W(bu + (mu - bu) * k, RW, Z);
    const Ru = (k, dz, dw) => W(bu + (mu - bu) * k, RW + (dw || 0), Z + (dz || 0));
    parts.push([depth(d, 6 * fk, RW) + (d.dy < -.5 ? 0 : .6), () => {
      const B = R(0), M = R(1);
      G.bar(c, ...R(.45), ...M, team === 'red' ? 2.2 : 1.8, GUN);                 // barrel
      G.bar(c, ...R(.93), ...M, team === 'red' ? 3.6 : 3, P.steel);              // muzzle brake
      G.bar(c, ...B, ...R(.3), 3.6, STOCK);                                      // stock
      const bt = Ru(0, -2.4), bu2 = Ru(0, 1.2); G.bar(c, ...bu2, ...bt, 2.2, P.rubber);
      if (s.bolt !== 2) { const m0 = Ru(.36, -1), m1 = Ru(.38, -3.2); G.bar(c, ...m0, ...m1, 2.2, GUN); } // magazine
      G.bar(c, ...R(.3), ...R(.52), 2.8, STOCK);                                 // fore-end
      const f2 = Ru(.62, -1), f3 = Ru(.72, -1.2); G.bar(c, ...f2, ...f3, .9, GUN);    // folded bipod
      [.27, .42].forEach(k => { const a = Ru(k, .8), b = Ru(k, 2.3); G.bar(c, ...a, ...b, 1, GUN); });
      const sc0 = Ru(.18, 2.7), sc1 = Ru(.5, 2.7), ob = Ru(.58, 2.7);
      G.bar(c, ...sc0, ...sc1, 2.2, VEST); G.bar(c, ...sc0, ...Ru(.24, 2.7), 2.8, VEST); G.bar(c, ...sc1, ...ob, 3.4, VEST);
      G.ell(c, ...ob, 1.1, 1.4, team === 'blue' ? '#5fb4ff' : '#1e222c', .8);
      if (team === 'blue') G.fx(c, o => G.halo(o, ob[0], ob[1], 4.5, '#5fb4ff'));
      if (s.glint) G.fx(c, o => { G.ell(o, ob[0] + .4, ob[1] - .6, 1.3, 1.3, '#fffbe8', 0); G.ell(o, ob[0] + .4, ob[1] - .6, 2.6, .5, G.rgba('#fffbe8', .8), 0); });
      // bolt handle: pulled back on frames bolt=1..2
      const bk = s.bolt === 2 ? -1.6 : s.bolt === 1 ? -.8 : 0, h0 = Ru(.3 + bk * .05, 0, -1.8), h1 = Ru(.3 + bk * .05, 0, -.2);
      G.bar(c, ...h1, ...h0, 1, P.steelLight);
      flash(c, M[0], M[1], Math.atan2(M[1] - B[1], M[0] - B[0]), s.fl);
      if (s.smoke) { const k = s.smoke; G.puff(c, M[0] + d.dx * 2 * k, M[1] - 3 * k, 1.6 + 1.6 * k, .75 - .35 * k, '#e9e4ee'); }
      if (s.casing) { const k = s.casing, e = Ru(.32, 1.5, -1.5); G.fx(c, o => { o.save(); o.translate(e[0] - d.dy * 3 * k, e[1] - 3 * k + (k > 1 ? 2 : 0)); o.rotate(k * 1.4); o.fillStyle = '#d9a441'; o.fillRect(-1.3, -.6, 2.6, 1.2); o.strokeStyle = G.OUT; o.lineWidth = .8; o.strokeRect(-1.3, -.6, 2.6, 1.2); o.restore(); }); }
    }]);
    // arms: right hand on the grip (pulls the bolt), left hand under the fore-end
    const hR = s.bolt ? [bu + (mu - bu) * (.3 + (s.bolt === 2 ? -.08 : -.04)), RW - 1.8, Z] : [bu + (mu - bu) * .3, RW - .6, Z - 1];
    const hL = [bu + (mu - bu) * .5, RW + .6, Z - 1.2];
    const arm = (sh, hd, w) => [depth(d, (sh[0] + hd[0]) / 2, w), () => { const a = pt(...sh), b = W(...hd); G.bar(c, ...a, ...b, 2.6, FAT); G.ell(c, ...b, 1.5, 1.4, GLOVE, .8); }];
    parts.push(arm([L, -2.8, 14.5], hR, -3.1), arm([L, 2.8, 14.5], hL, 2.8));
    parts.sort((a, b) => a[0] - b[0]).forEach(q => q[1]());
  }

  TOWERS.sniper_nest = TW;
})();
