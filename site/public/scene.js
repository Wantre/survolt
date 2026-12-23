// La planète de Survolt, avec le même calcul de lumière que dans l'appli (design/scene.hlsl).
// Une seule scène pour toute la page : chaque partie ne fait que déplacer la caméra.
(() => {
  'use strict';
  const toile = document.getElementById('scene'), calme = matchMedia('(prefers-reduced-motion: reduce)');
  const P = {
    azur: { o: [.004, .010, .030], m: [.06, .22, .60], c: [.88, .96, 1], b: [.24, .60, 1, 1.25], v: [1, .84, .55, .9], a: '#4abdea' },
    cramoisi: { o: [.030, .003, .008], m: [.50, .06, .09], c: [1, .86, .84], b: [1, .20, .24, 1.35], v: [1, .75, .5, .6], a: '#ff4d55' },
    soufre: { o: [.012, .012, .014], m: [.25, .255, .27], c: [.93, .93, .92], b: [.78, .78, .75, 1], v: [1, .90, .02, 2.4], a: '#f6e500' },
    ambre: { o: [.008, .010, .016], m: [.24, .27, .33], c: [.95, .96, .98], b: [.66, .73, .85, 1], v: [1, .50, .16, 2.6], a: '#f5964a' },
    glace: { o: [.016, .020, .030], m: [.33, .38, .45], c: [1, 1, 1], b: [.80, .90, 1, 1.35], v: [1, 1, 1, .8], a: '#e8f0f7' },
  };
  P.nuit = { ...P.azur, v: [1, .80, .48, 2.2] };

  // Cadrages en pixels, repris de l'appli. En écran étroit, la planète reste en bas, hors du texte.
  const etroit = (w, h) => w < 900 || w / h < .95;
  const C = {
    coin: (w, h) => etroit(w, h) ? [w * .6, h * 1.13, Math.min(h * .33, w * .78)] : w / h < 1.5 ? [w * .87, h, w * .33] : [w * .79, h, h * .54],
    gauche: (w, h) => etroit(w, h) ? bas(w, h) : [.115 * h + 50 - .62 * h, .585 * h, .62 * h],
    droite: (w, h) => etroit(w, h) ? lueur(w, h) : [w - (.10 * h + 40) + .66 * h, .56 * h, .66 * h],
    horizon: (w, h) => etroit(w, h) ? lueur(w, h) : [w * .5, h * .80 + w * .85, w * .85],
    loin: (w, h) => etroit(w, h) ? lueur(w, h) : [w * .88, h * .24, h * .085],
    face: (w, h) => etroit(w, h) ? lueur(w, h) : [w * .765, h * .55, Math.min(h * .335, w * .205)],
    seuil: (w, h) => etroit(w, h) ? lueur(w, h) : [w * .5, h * .925 + w * .85, w * .85],
    liste: (w, h) => etroit(w, h) ? lueur(w, h) : C.gauche(w, h),
    centre: (w, h) => [w * .5, h * .46, Math.min(h * .31, w * .42)],
  };
  const bas = (w, h) => [w * .5, h * .93 + w * 1.2, w * 1.2], lueur = (w, h) => [w * .5, h * 1.01 + w * 1.2, w * 1.2]; // la lueur seule, sous un long texte
  // cadre, angle du soleil, profondeur du soleil, latitude, force, palette
  const POSES = {
    nuit: ['centre', 100, -.985, .3, .02, 'nuit'], aube: ['centre', 62, -.62, .3, 1.25, 'nuit'],
    accueil: ['coin', 128, .20, .35, 1, 'azur'], jeu: ['coin', 120, .05, .35, 1.05, 'cramoisi'], charge: ['coin', 134, .26, .35, 1, 'ambre'], repos: ['coin', 160, -.45, .35, 1, 'nuit'],
    use: ['face', 100, -.84, .3, .75, 'nuit'], neuf: ['face', 100, .46, .3, 1.05, 'azur'], mirage: ['seuil', 74, -.32, .2, .8, 'nuit'], systemes: ['liste', 34, .16, -.05, .7, 'soufre'], v_renaissance: ['gauche', -4, -.10, .3, .9, 'azur'], v_systemes: ['gauche', 34, .16, -.05, .7, 'soufre'],
    film: ['gauche', 24, -.30, .3, .9, 'nuit'], v_accueil: ['gauche', -22, .10, .35, .9, 'azur'], v_jeux: ['gauche', 12, .02, .2, .95, 'cramoisi'], v_optimisations: ['gauche', -14, .05, .15, .62, 'soufre'], v_applications: ['gauche', -34, .12, .5, .72, 'ambre'],
    v_internet: ['gauche', -22, .02, -.2, .95, 'azur'], v_fichiers: ['gauche', 10, -.12, .7, .68, 'soufre'], v_sante: ['gauche', -44, -.08, .1, .8, 'ambre'], v_gains: ['gauche', -6, .22, -.35, .62, 'glace'],
    gains: ['gauche', 18, .10, -.35, .62, 'glace'], confiance: ['droite', 196, .02, .5, .7, 'soufre'], installer: ['horizon', 74, -.12, .2, 1.1, 'azur'], questions: ['loin', 128, .1, .3, .9, 'glace'], fin: ['centre', 58, -.55, .3, 1.3, 'nuit'],
  };

  const VS = 'attribute vec2 p;void main(){gl_Position=vec4(p,0.,1.);}';
  const FS = `precision highp float;
uniform sampler2D carte;uniform vec4 Vue,Tour,Soleil,Bord,Villes;uniform vec3 Ombre,Milieu,Clair;uniform vec2 taille;
float s1(float x){return clamp(x,0.,1.);}
vec3 lire(float x,float y){return texture2D(carte,vec2(fract(x),y)).rgb;}
vec2 alea(vec2 c){return fract(sin(vec2(dot(c,vec2(127.1,311.7)),dot(c,vec2(269.5,183.3))))*43758.5453);}
void main(){
  vec2 uv=vec2(gl_FragCoord.x,taille.y-gl_FragCoord.y)/taille;
  vec2 p=vec2(uv.x*Vue.w-Vue.x,Vue.y-uv.y);float r=length(p)/Vue.z;vec2 dir=p/(Vue.z*max(r,.0001));vec3 S=Soleil.xyz;float puls=Soleil.w;
  float z=sqrt(s1(1.-r*r));vec3 c=vec3(0.);float d=0.;
  if(r<1.02){
    vec3 n=vec3(p/Vue.z,z);float ca=cos(Tour.y),sa=sin(Tour.y);vec3 m=vec3(n.x,n.y*ca-n.z*sa,n.y*sa+n.z*ca);
    vec2 g=vec2(atan(m.x,m.z)/6.2831853+Tour.x,.5-asin(clamp(m.y,-1.,1.))/3.1415927);
    vec3 t=lire(g.x,g.y);float nu=lire(g.x+Tour.z,g.y).g;float om=lire(g.x+Tour.z+S.x*.004,g.y-S.y*.004).g;float relief=lire(g.x+S.x*.0012,g.y-S.y*.0012).r;
    d=dot(n,S);float jour=smoothstep(-.10,.42,d);float sol=t.r*(1.+(t.r-relief)*2.4);float l=mix(sol*(1.-om*.55),.97,nu*.93);
    float eau=s1(1.-t.r*6.);float reflet=pow(s1(dot(reflect(-S,n),vec3(0.,0.,1.))),26.)*eau*(1.-nu)*.5;l=s1(l*jour*1.12+reflet*jour);
    c=mix(Ombre,Milieu,s1(l*2.3));c=mix(c,Clair,s1(l*1.75-.62));
    float nuit=1.-smoothstep(-.16,.10,d);c+=Villes.rgb*t.b*(1.-nu*.8)*nuit*Villes.a;
    float bj=s1(d*1.25+.34);c+=Bord.rgb*pow(1.-z,2.6)*bj*1.05*puls;c=mix(c,Clair,s1(pow(1.-z,9.)*bj*1.1*puls));
  }
  float e=max(r-1.,0.);float lum=s1(dot(dir,S.xy)*.8+.28+S.z*.3);
  float halo=(exp(-e*95.)*.95+exp(-e*17./Bord.a)*.36+exp(-e*4.6/Bord.a)*.13)*lum*lum;
  vec2 so=p/Vue.z-normalize(S.xy+.0001);float pres=s1(.55-S.z)*puls;float q=dot(so,so);float eclat=exp(-q*26.)*.55+exp(-q*340.)*1.1;
  vec3 air=(Bord.rgb*halo+mix(Bord.rgb,Clair,.6)*eclat*pres*.8)*puls;
  float a=s1((1.-r)*Vue.z*Tour.w+.5);
  vec2 k=vec2(uv.x*Vue.w,uv.y)*13.+vec2(Tour.x*2.6,0.);vec2 cell=floor(k);vec2 h=alea(cell);vec2 h2=alea(cell+19.);
  float et=step(.52,h2.x)*exp(-pow(length(k-cell-.12-h*.76)*Tour.w/13.*.95/(.5+h2.y*.55),2.))*(.18+.82*h2.y*h2.y);
  vec3 o=mix(vec3(.0157,.0235,.0392)+et*vec3(.82,.9,1.)*(1.-s1(halo*2.))+air,c+Clair*eclat*pres*.35,a);
  float b=fract(sin(dot(uv,vec2(12.9898,78.233)))*43758.5453)-.5;
  gl_FragColor=vec4(clamp(o+b*.011*s1(dot(o,vec3(1.))*12.),0.,1.),1.);
}`;

  const gl = toile.getContext('webgl', { alpha: false, antialias: false, powerPreference: 'low-power' });
  const etat = { w: 1, h: 1, x: 0, y: 0, r: 0, pret: false }; let U = {}, nom = 'accueil', vif = 0, qualite = 1, lon = .08, nuage = 0, image = 0, dernier = 0, defile = 0; const suite = [];
  let v = [], vit = [], but = [], raideur = 5.4;

  function vecteur(n) {
    const q = POSES[n], p = P[q[5]], c = C[q[0]](etat.w, etat.h);
    return [...c, q[1], q[2], q[3], q[4], ...p.o, ...p.m, ...p.c, ...p.b, ...p.v];
  }
  function dessiner() {
    const w = etat.w, h = etat.h, a = v[3] * Math.PI / 180, s = Math.sqrt(Math.max(0, 1 - v[4] * v[4])); etat.x = v[0]; etat.y = v[1]; etat.r = v[2];
    for (const f of suite) f(etat); if (!gl || !etat.pret) return;
    gl.uniform4f(U.Vue, v[0] / h, v[1] / h, v[2] / h, w / h); gl.uniform4f(U.Tour, (lon + defile) % 1, v[5], nuage % 1, toile.height); gl.uniform4f(U.Soleil, Math.cos(a) * s, Math.sin(a) * s, v[4], v[6]);
    gl.uniform3f(U.Ombre, v[7], v[8], v[9]); gl.uniform3f(U.Milieu, v[10], v[11], v[12]); gl.uniform3f(U.Clair, v[13], v[14], v[15]); gl.uniform4f(U.Bord, v[16], v[17], v[18], v[19]); gl.uniform4f(U.Villes, v[20], v[21], v[22], v[23]);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
  }
  // Ressort amorti : un changement de cap en plein mouvement reste fluide
  function avancer(dt) {
    let reste = 0; const n = Math.max(1, Math.ceil(dt / .012)), p = dt / n;
    for (let i = 0; i < v.length; i++) {
      for (let j = 0; j < n; j++) { vit[i] += (raideur * raideur * (but[i] - v[i]) - 2 * raideur * vit[i]) * p; v[i] += vit[i] * p; }
      reste = Math.max(reste, Math.abs(but[i] - v[i]) / (i < 3 ? etat.h : i === 3 ? 90 : 1));
    }
    return reste > .0006;
  }
  let lents = 0, vus = 0;
  function tour(t) {
    image = 0; if (document.hidden) return; const dt = Math.min(.05, (t - dernier) / 1000 || .016); if (vif > t && t - dernier < 200) { vus++; if (t - dernier > 38) lents++; if (vus === 40) { if (lents > 20 && qualite > .4) { qualite *= .62; taille(true); } vus = lents = 0; } } dernier = t;
    if (!calme.matches) { lon += dt * .0014; nuage += dt * .0008; }
    if (avancer(dt)) vif = t + 120; dessiner();
    if (vif > t) demander(); else if (!calme.matches) setTimeout(demander, 80); // au repos : 12 images par seconde, comme dans l'appli
  }
  function demander() { if (!image) image = requestAnimationFrame(tour); }
  function taille(force) {
    const w = innerWidth, h = etroit(innerWidth, innerHeight) && !force && Math.abs(innerHeight - etat.h) < 140 && innerWidth === etat.w ? etat.h : innerHeight; if (!force && w === etat.w && h === etat.h) return;
    etat.w = w; etat.h = h; const d = Math.min(devicePixelRatio || 1, 1.5) * qualite; toile.width = Math.round(w * d); toile.height = Math.round(h * d); toile.style.height = h + 'px'; if (gl && U.Vue) { gl.viewport(0, 0, toile.width, toile.height); gl.uniform2f(U.taille, toile.width, toile.height); }
    but = vecteur(nom); v = but.slice(); vit = but.map(() => 0); vif = performance.now() + 100; demander();
  }

  window.Scene = {
    etat, calme, etroit: () => etroit(etat.w, etat.h), anneaux: () => !etroit(etat.w, etat.h) && etat.w / etat.h >= 1.5,
    aller(n, r = 5.4) { if (!POSES[n] || n === nom) return; nom = n; raideur = r; but = vecteur(n); if (calme.matches) { v = but.slice(); vit = but.map(() => 0); } document.documentElement.style.setProperty('--accent', P[POSES[n][5]].a); vif = performance.now() + 200; demander(); },
    placer(n) { nom = n; but = vecteur(n); v = but.slice(); vit = but.map(() => 0); dessiner(); },
    suivre(f) { suite.push(f); }, defiler(x) { defile = x; vif = performance.now() + 160; demander(); }, pret: null,
  };

  if (gl) {
    const s = (t, src) => { const x = gl.createShader(t); gl.shaderSource(x, src); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(x)); return x; };
    const p = gl.createProgram(); gl.attachShader(p, s(gl.VERTEX_SHADER, VS)); gl.attachShader(p, s(gl.FRAGMENT_SHADER, FS)); gl.linkProgram(p); gl.useProgram(p);
    for (const n of ['carte', 'Vue', 'Tour', 'Soleil', 'Bord', 'Villes', 'Ombre', 'Milieu', 'Clair', 'taille']) U[n] = gl.getUniformLocation(p, n);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); const l = gl.getAttribLocation(p, 'p'); gl.enableVertexAttribArray(l); gl.vertexAttribPointer(l, 2, gl.FLOAT, false, 0, 0);
    window.Scene.pret = new Promise(ok => {
      const im = new Image(); im.onerror = ok; im.onload = () => {
        gl.bindTexture(gl.TEXTURE_2D, gl.createTexture()); gl.pixelStorei(gl.UNPACK_COLORSPACE_CONVERSION_WEBGL, gl.NONE); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGB, gl.RGB, gl.UNSIGNED_BYTE, im);
        for (const [k, x] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.REPEAT], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, k, x);
        etat.pret = true; toile.classList.add('prete'); demander(); ok();
      };
      im.src = toile.dataset.carte + (Math.max(innerWidth, innerHeight) * (devicePixelRatio || 1) > 1100 ? '2048' : '1024') + '.jpg';
    });
  } else { document.documentElement.classList.add('sans-gl'); window.Scene.pret = Promise.resolve(); }
  taille(true); addEventListener('resize', () => taille()); document.addEventListener('visibilitychange', demander);
})();
