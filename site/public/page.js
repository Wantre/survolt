(() => {
  'use strict';
  const S = window.Scene, $ = (q, r = document) => r.querySelector(q), $$ = (q, r = document) => [...r.querySelectorAll(q)], racine = document.documentElement, NS = 'http://www.w3.org/2000/svg';
  const svg = (n, a = {}, t) => { const e = document.createElementNS(NS, n); for (const k in a) e.setAttribute(k, a[k]); if (t != null) e.textContent = t; return e; };
  const francais = racine.lang === 'fr', immobile = () => S.calme.matches, borner = (x, a, b) => Math.min(b, Math.max(a, x));

  // ---------------- titres : le mot s'assemble par tranches, comme dans l'appli ----------------
  function assembler(e, mot, retard = 0) {
    let m = $('.mot', e); if (!m) { m = document.createElement('span'); m.className = 'mot'; m.textContent = e.textContent; e.replaceChildren(m); } if (mot != null) m.textContent = mot; $$('.tr', e).forEach(t => t.remove()); if (immobile() || !e.animate) return;
    e.classList.add('joue'); const n = 4, ecart = Math.min(300, e.offsetWidth * .55), fins = [];
    for (let i = 0; i < n; i++) {
      const t = document.createElement('span'); t.className = 'tr'; t.setAttribute('aria-hidden', 'true'); t.textContent = m.textContent; t.style.setProperty('--a', i ? `${8 + 84 * i / n}%` : '-60%'); t.style.setProperty('--b', i < n - 1 ? `calc(${92 - 84 * (i + 1) / n}% - .6px)` : '-60%'); e.append(t);
      fins.push(t.animate([{ transform: `translateX(${(i % 2 ? 1 : -1) * ecart}px)`, opacity: 0 }, { opacity: 1, offset: .3 }, { transform: 'none', opacity: 1 }], { duration: 760, delay: retard + i * 55, easing: 'cubic-bezier(.12,.9,.2,1)', fill: 'both' }).finished);
    }
    Promise.all(fins).then(() => { if (fins.length && $('.tr', e)) { $$('.tr', e).forEach(t => t.remove()); e.classList.remove('joue'); } }, () => { });
  }

  // ---------------- anneaux : d'abord ton PC, puis les jauges du pilote ----------------
  const zone = $('#anneaux'), K = [1.43, 1.32, 1.21, 1.10], anneaux = K.map(() => { const g = svg('g'), a = { c: svg('circle'), p: svg('path'), n: svg('rect', { width: 8, height: 8 }), b: svg('rect', { width: 5, height: 5, class: 'bout' }), v: svg('text'), t: svg('text', { class: 'nom' }), g, part: 0, vu: 0 }; g.append(a.c, a.p, a.n, a.b, a.v, a.t); zone.append(g); return a; });
  const T = francais ? ['Processeur', 'Graphique', 'Écran', 'Image', 'Mémoire', 'Disque', 'fils'] : ['Processor', 'Graphics', 'Screen', 'Picture', 'Memory', 'Drive', 'threads']; let mode = '', chez = [];
  function jauges(l) { l.forEach((x, i) => { const a = anneaux[i]; a.g.style.display = x ? '' : 'none'; if (!x) return; a.part = x.part; a.v.textContent = x.valeur; a.t.style.display = ''; a.t.textContent = x.nom; a.large = a.nom = 0; }); S.defiler(position()); }
  S.suivre(e => {
    if (!zone.classList.contains('la')) return;
    anneaux.forEach((a, i) => {
      a.vu += (a.part - a.vu) * (immobile() ? 1 : .1); if (Math.abs(a.part - a.vu) > .004) S.defiler(position()); const r = e.r * K[i], q = (90 + 58 * Math.max(.04, a.vu)) * Math.PI / 180, x = e.x + r * Math.cos(q), y = e.y - r * Math.sin(q);
      a.c.setAttribute('cx', e.x); a.c.setAttribute('cy', e.y); a.c.setAttribute('r', r); a.p.setAttribute('d', `M${e.x} ${e.y - r}A${r} ${r} 0 0 0 ${x} ${y}`); a.n.setAttribute('x', x - 4); a.n.setAttribute('y', y - 4); a.b.setAttribute('x', e.x - 2.5); a.b.setAttribute('y', e.y - r - 2.5);
      a.v.setAttribute('x', e.x + 15); a.v.setAttribute('y', e.y - r + 5.5); if (!a.large) a.large = a.v.getComputedTextLength(); a.t.setAttribute('x', e.x + 15 + Math.max(62, a.large + 16)); a.t.setAttribute('y', e.y - r + 4.5); if (!a.nom) a.nom = a.t.getComputedTextLength() || 70; a.t.style.display = e.x + 15 + Math.max(62, a.large + 16) + a.nom > e.w - 12 ? 'none' : '';
    });
  });
  function carte() {
    try { const g = document.createElement('canvas').getContext('webgl'), x = g.getExtension('WEBGL_debug_renderer_info'); let n = g.getParameter(x ? x.UNMASKED_RENDERER_WEBGL : g.RENDERER) || ''; g.getExtension('WEBGL_lose_context')?.loseContext(); n = (n.match(/ANGLE \([^,]+, (.+?)(?: \(0x[\da-f]+\))? (?:Direct3D|OpenGL|Vulkan)/i)?.[1] || n).replace(/^ANGLE Metal Renderer: /, '').replace(/NVIDIA |\(R\)|\(TM\)|, or similar| Graphics$|\/PCIe.*|Laptop GPU/g, '').trim(); return n.length > 2 && n.length < 34 && !/webkit|swiftshader|basic render|mozilla/i.test(n) ? n : null; } catch { return null; }
  }
  async function materiel() {
    const l = [], fils = navigator.hardwareConcurrency; if (fils) l.push({ nom: T[0], valeur: `${fils} ${T[6]}`, part: fils / 32 }); const g = carte(); if (g) l.push({ nom: T[1], valeur: g, part: 1 });
    const d = []; await new Promise(ok => { let a = 0; const f = t => { if (a) d.push(t - a); a = t; d.length < 45 ? requestAnimationFrame(f) : ok(); }; requestAnimationFrame(f); }); const m = 1000 / d.sort((a, b) => a - b)[d.length >> 1], hz = [30, 60, 72, 75, 90, 100, 120, 144, 165, 180, 200, 240, 280, 300, 360, 480].find(x => Math.abs(x - m) / x < .035); if (hz) l.push({ nom: T[2], valeur: `${hz} Hz`, part: hz / 240 });
    const w = Math.round(screen.width * devicePixelRatio), h = Math.round(screen.height * devicePixelRatio); l.push({ nom: T[3], valeur: `${w} x ${h}`, part: Math.max(w, h) / 3840 }); chez = l.slice(0, 4).map(x => ({ ...x, part: borner(x.part, .1, 1) })); while (chez.length < 4) chez.unshift(null); if (mode === 'chez') jauges(chez); $('#accueil .lecture').hidden = !S.anneaux();
  }
  const etats = JSON.parse($('#etats').textContent); let etat = 'accueil';
  const charge = () => etats[etat].v.map((v, i) => ({ nom: [T[0], T[1], T[4], T[5]][i], valeur: `${v}${francais ? ' ' : ''}%`, part: v / 100 }));
  let usure = .72; const fatigue = () => [null, null, null, { nom: francais ? 'Usure' : 'Wear', valeur: `${Math.round(usure * 100)}${francais ? ' ' : ''}%`, part: usure }];
  function montrer(m) { if (m === mode) return; mode = m; zone.classList.toggle('la', !!m && S.anneaux()); if (m === 'usure') jauges(fatigue()); else if (m === 'chez') jauges(chez.length ? chez : [null, null, null, null]); else if (m === 'pilote') jauges(charge()); }

  // ---------------- le pilote : quatre situations à essayer ----------------
  function choisir(n, anime = true) {
    etat = n; const e = etats[n]; $$('[data-etat]').forEach(b => b.setAttribute('aria-pressed', b.dataset.etat === n)); if (anime) assembler($('#etat'), e.mot); $('#etat-phrase').textContent = e.phrase; $('#etat-actions').replaceChildren(...e.l.map(t => { const l = document.createElement('li'); l.textContent = t; return l; })); $('#pilote').dataset.pose = n; if (anime) { S.aller(n); if (mode === 'pilote') jauges(charge()); }
  }
  $$('[data-etat]').forEach(b => b.addEventListener('click', () => choisir(b.dataset.etat))); choisir('accueil', false);

  // ---------------- renaissance : on la joue, étape par étape ----------------
  const mot = $('#usure'), partieR = $('#renaissance'), renaitre = $('#renaitre'), etapes = $$('.mue li').map(l => ({ l, t: $('span', l), avant: $('span', l).textContent }));
  function vieillir(u, pose) { usure = u; partieR.dataset.pose = pose; if (mode === 'usure') jauges(fatigue()); S.aller(pose, 2.2); }
  renaitre.addEventListener('click', async () => {
    renaitre.disabled = true; etapes.forEach(e => { e.l.className = ''; e.t.textContent = e.avant; }); if (partieR.dataset.pose === 'neuf') { vieillir(.72, 'use'); assembler(mot, mot.dataset.use); await new Promise(f => setTimeout(f, 1100)); } assembler(mot, mot.dataset.pendant); const pas = immobile() ? 60 : 480;
    for (const [i, e] of etapes.entries()) { e.l.className = 'cours'; if (i === 1) vieillir(.55, 'neuf'); await new Promise(f => setTimeout(f, pas)); e.l.className = 'fait'; e.t.textContent = e.l.dataset.apres; usure = .72 - .09 * (i + 1); if (mode === 'usure') jauges(fatigue()); }
    vieillir(.08, 'neuf'); assembler(mot, mot.dataset.neuf); renaitre.textContent = renaitre.dataset.encore; renaitre.disabled = false;
  });

  // ---------------- mirage : une vidéo double, coupée par la ligne ----------------
  {
    const boite = $('.compare'), v = $('video', boite), t = $('canvas', boite), x = t.getContext('2d'), curseur = $('input', boite), bouton = $('.lecteur', boite); let visible = false, stop = immobile(), arme = false, touche = false, depart = 0; v.controls = false;
    const part = () => { const m = 22 / boite.clientWidth; return m + curseur.value / 100 * (1 - 2 * m); };
    function peindre() { const p = part(); boite.style.setProperty('--x', p * 100 + '%'); if (v.readyState < 2) return; const c = Math.round(p * 960); if (c > 0) x.drawImage(v, 0, 0, c, 540, 0, 0, c, 540); if (c < 960) x.drawImage(v, 960 + c, 0, 960 - c, 540, c, 0, 960 - c, 540); }
    // Sans intervention, la ligne balaie doucement une fois pour montrer qu'elle se déplace
    function image(h) { arme = false; if (!touche && depart && !stop) { const k = Math.max(0, h - depart) / 3600; if (k < 1) curseur.value = 50 - 26 * Math.sin(k * 2 * Math.PI); else { curseur.value = 50; touche = true; } } peindre(); armer(); }
    function armer() { if (arme || v.paused) return; arme = true; v.requestVideoFrameCallback ? v.requestVideoFrameCallback(image) : requestAnimationFrame(image); }
    function regler() { if (visible && !stop) v.play().then(() => { depart ||= performance.now() + 500; armer(); }, () => { stop = true; regler(); }); else v.pause(); bouton.classList.toggle('arret', stop); bouton.setAttribute('aria-label', stop ? bouton.dataset.lire : bouton.dataset.pause); }
    curseur.step = .1; curseur.addEventListener('input', () => { touche = true; peindre(); }); bouton.addEventListener('click', () => { stop = !stop; regler(); }); addEventListener('resize', peindre);
    new IntersectionObserver(([e]) => { visible = e.isIntersecting; regler(); }, { threshold: .3 }).observe(boite); peindre();
  }

  // ---------------- les écrans : le défilement passe de l'un à l'autre ----------------
  const bloc = $('#ecrans'), vues = $$('.ecrans article'), menu = $('.menu-arc'), arc = $('.arc'), film = $('video', bloc), lecteur = $('.lecteur', bloc); let vue = -1, pas = 0, grand = false, arret = immobile();
  const boutons = vues.map((v, i) => { const b = document.createElement('button'); b.type = 'button'; b.textContent = v.dataset.nom; const s = svg('svg', { viewBox: '-50 -50 100 100', 'aria-hidden': 'true' }); s.append(svg('path', { d: 'M0-48 6-6 48 0 6 6 0 48-6 6-48 0-6-6Z' })); b.append(s); b.addEventListener('click', () => scrollTo({ top: bloc.offsetTop + i * pas + 2, behavior: immobile() ? 'auto' : 'smooth' })); menu.append(b); return b; });
  function regler() {
    grand = !S.etroit(); document.body.classList.toggle('grand', grand); const h = innerHeight; pas = Math.round(h * .62); bloc.style.setProperty('--pas', pas + 'px'); bloc.style.setProperty('--n', vues.length - 1); if (!grand) { arc.replaceChildren(); return; }
    const r = .62 * h, cx = .115 * h + 50 - r, cy = .585 * h, R = r * 1.16, n = boutons.length; arc.replaceChildren(svg('circle', { cx, cy, r: R }));
    boutons.forEach((b, i) => { const y = cy + (i - (n - 1) / 2) * Math.min(58, .069 * h); b.style.top = y + 'px'; b.style.left = cx + Math.sqrt(R * R - (y - cy) ** 2) + 'px'; });
    for (let i = 0; i < 27; i++) { const a = (27 - i * 54 / 26) * Math.PI / 180; arc.append(svg('line', { x1: cx + Math.cos(a) * r * 1.035, y1: cy - Math.sin(a) * r * 1.035, x2: cx + Math.cos(a) * r * 1.068, y2: cy - Math.sin(a) * r * 1.068 })); } graduer();
  }
  function graduer() { const f = grand ? borner((scrollY - bloc.offsetTop) / (pas * (vues.length - 1)), 0, 1) : 0; $$('line', arc).forEach((l, i) => l.classList.toggle('vu', i <= f * 26 + .01)); }
  function passer(i) {
    if (i === vue) return; const avant = vue; vue = i; vues.forEach((v, j) => v.classList.toggle('la', j === i)); boutons.forEach((b, j) => j === i ? b.setAttribute('aria-current', 'true') : b.removeAttribute('aria-current'));
    for (const j of [i, i + 1]) $('img', vues[j] || bloc)?.setAttribute('loading', 'eager'); if (grand && avant >= 0) assembler($('.titre', vues[i])); tourner();
  }
  let filmVu = false; function tourner() { const joue = filmVu && !arret && (!grand || vue === 0); if (joue) film.play().catch(() => { arret = true; peindre(); }); else film.pause(); peindre(); } function peindre() { lecteur.classList.toggle('arret', arret); lecteur.setAttribute('aria-label', arret ? lecteur.dataset.lire : lecteur.dataset.pause); }
  lecteur.addEventListener('click', () => { arret = !arret; tourner(); }); new IntersectionObserver(([e]) => { filmVu = e.isIntersecting; tourner(); }, { threshold: .4 }).observe(film);

  // ---------------- le défilement déplace la caméra ----------------
  const parties = $$('main > section'), liens = new Map($$('.boite a').map(a => [a.hash.slice(1), a])), position = () => scrollY / innerHeight * .022; let entree = true, courante = '';
  function suivre() {
    if (entree) return; const milieu = scrollY + innerHeight * .52, p = parties.find(x => milieu < x.offsetTop + x.offsetHeight) || parties.at(-1); let pose = p.dataset.pose;
    if (p === bloc) { if (grand) { passer(borner(Math.round((scrollY - bloc.offsetTop) / pas), 0, vues.length - 1)); graduer(); } pose = vues[Math.max(0, vue)].dataset.pose; }
    montrer(p.id === 'accueil' ? 'chez' : p.id === 'pilote' ? 'pilote' : p.id === 'renaissance' ? 'usure' : ''); S.aller(pose); S.defiler(position());
    if (p.id !== courante) { courante = p.id; for (const [id, a] of liens) id === courante ? a.setAttribute('aria-current', 'true') : a.removeAttribute('aria-current'); }
  }
  let attente = 0; addEventListener('scroll', () => { attente ||= requestAnimationFrame(() => { attente = 0; suivre(); }); }, { passive: true });
  const rail = $('.ecrans'); rail.addEventListener('scroll', () => { if (grand) return; passer(borner(Math.round(rail.scrollLeft / (vues[1].offsetLeft - vues[0].offsetLeft)), 0, vues.length - 1)); suivre(); }, { passive: true });
  addEventListener('resize', () => { regler(); const m = mode; mode = '-'; montrer(m); $$('.lecture').forEach(l => l.hidden = !S.anneaux()); suivre(); });

  // ---------------- boutons copier ----------------
  $$('.copier').forEach(b => b.addEventListener('click', async () => { const t = b.textContent; try { await navigator.clipboard.writeText(b.dataset.texte); b.textContent = b.dataset.fait; } catch { getSelection().selectAllChildren($('code', b.parentElement)); return; } setTimeout(() => b.textContent = t, 1800); }));
  $$('.boite').forEach(b => b.style.setProperty('--l', $('span', b).offsetWidth / 2 + 7 + 'px')); document.fonts?.ready.then(() => $$('.boite').forEach(b => b.style.setProperty('--l', $('span', b).offsetWidth / 2 + 7 + 'px')));

  // ---------------- ouverture : l'étoile s'allume, le nom s'assemble, le jour se lève ----------------
  async function ouvrir() {
    regler(); passer(0); $('#pilote .lecture').hidden = !S.anneaux(); const titre = $('#accueil .titre'), haut = scrollY < innerHeight * .4 && !location.hash && !immobile(), dormir = ms => new Promise(f => setTimeout(f, ms));
    if (haut) {
      const reste = $$('.barre, #accueil .gauche > :not(h1)'); titre.style.opacity = 0; reste.forEach(e => e.style.opacity = 0); S.placer('nuit'); await Promise.race([Promise.all([S.pret, document.fonts?.ready]), dormir(1800)]);
      const e = $('#etoile'); e.animate([{ opacity: 0, transform: 'scale(0) rotate(-60deg)' }, { opacity: 1, transform: 'scale(1)', offset: .42 }, { opacity: 1, transform: 'scale(.9)', offset: .7 }, { opacity: 0, transform: 'scale(2.2)' }], { duration: 950, easing: 'cubic-bezier(.3,.7,.2,1)' }); await dormir(330);
      S.aller('accueil', 3.1); await dormir(330); titre.style.opacity = ''; assembler(titre); reste.forEach((x, i) => { x.style.opacity = ''; x.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 700, delay: 380 + i * 90, fill: 'backwards' }); });
    } else S.placer('accueil');
    entree = false; suivre(); setTimeout(materiel, haut ? 900 : 200);
  }
  ouvrir();
})();
