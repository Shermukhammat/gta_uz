// Draws cars with the real shaders of the game in a browser without a window.
//   python3 mesh.py <Assets> /tmp/shade/m nexia2 ;  node bench.js <jobs.json> <mesh folder> <out folder>
// A job: { name, car, eye:[x,y,z], at:[x,y,z], fov, size:[w,h], paint:[r,g,b], values:{ _Dent0:[..] }, glass:{..},
//          pieces:[ { part:3, matrix:[16 numbers, row by row], values:{}, lining:true, window:10 } ], hide:['Interior'] }          Unity's axes, metres. lining = with its inner side, window = with this part of the glass.
const fs = require('fs'), path = require('path'), { execFileSync } = require('child_process'), { chromium } = require('playwright');
//          also:[ { car:'hero', show:['Body'] } ] draws meshes of another file with it, in the space of the car
//          level:1 draws the car as it is further away, report:8 counts the pixels brighter than 8 and those that are no number
// HALF=1 calculates with 16 bits like a phone does, SHADERS=<folder> takes other shader files.
const [jobsFile, meshes, out] = process.argv.slice(2), here = __dirname, S = (process.env.SHADERS || here + '/../../Game/Assets/Cars/Shaders') + '/';
const tmp = fs.mkdtempSync('/tmp/shade-');
for (const [n, f, p] of [['paint', 'UZCarPaint', 'Forward'], ['glass', 'UZCarGlass', 'Forward']]) execFileSync('python3', [here + '/glsl.py', S + f + '.shader', p, tmp + '/' + n], { stdio: ['ignore', 'ignore', 'inherit'] });
const read = f => fs.readFileSync(f), sh = {};
// every step of a fragment shader rounded to 16 bits: more than 65504 is infinite, less than 0.00006 is nothing
const half = f => { if (!process.env.HALF) return f;
  const own = x => x.replace(/\b(normalize|dot|reflect|mix|sqrt|inversesqrt|clamp|min|max)\(/g, 'h_$1(');
  f = f.replace(/^(\s*)(?:mediump )?(float|vec[234]) (\w+) = (.*);$/gm, (_, a, t, n, x) => `${a}${t} ${n} = f16(${t}(${own(x)}));`).replace(/mediump /g, '').replace('precision float', 'precision highp float');
  const each = g => ['float', 'vec2', 'vec3', 'vec4'].map(g).join('\n'), all = (t, c) => t == 'float' ? c('') : `${t}(${[...'xyzw'].slice(0, +t[3]).map(k => c('.' + k)).join(',')})`;
  return f.replace('void main()', `uniform highp float zero;
float f16(float x){float a=abs(x);if(a>65519.)return x>0.?1./zero:-1./zero;if(a<6.1e-5)return 0.;return unpackHalf2x16(packHalf2x16(vec2(x,0.))).x;}
vec2 f16(vec2 v){return vec2(f16(v.x),f16(v.y));} vec3 f16(vec3 v){return vec3(f16(v.x),f16(v.y),f16(v.z));} vec4 f16(vec4 v){return vec4(f16(v.x),f16(v.y),f16(v.z),f16(v.w));}
float n1(float a,float b,bool least){return isnan(a)?b:isnan(b)?a:least?(a<b?a:b):(a>b?a:b);}
float h_inversesqrt(float x){return x==0.?1./zero:isinf(x)?0.:f16(inversesqrt(x));}
float h_sqrt(float x){return ${process.env.SQRT ? 'f16(x*h_inversesqrt(x))' : 'f16(sqrt(x))'};}
${each(t => `${t} h_min(${t} a,${t} b){return ${all(t, k => `n1(a${k},b${k},true)`)};} ${t} h_max(${t} a,${t} b){return ${all(t, k => `n1(a${k},b${k},false)`)};} ${t} h_clamp(${t} x,${t} a,${t} b){return h_min(h_max(x,a),b);} ${t} h_mix(${t} a,${t} b,${t} k){return f16(a+f16(f16(b-a)*k));}` + (t == 'float' ? '' : ` ${t} h_clamp(${t} x,float a,float b){return h_clamp(x,${t}(a),${t}(b));} ${t} h_mix(${t} a,${t} b,float k){return h_mix(a,b,${t}(k));} ${t} h_max(${t} a,float b){return h_max(a,${t}(b));} ${t} h_min(${t} a,float b){return h_min(a,${t}(b));}
float h_dot(${t} a,${t} b){float s=0.;${[...'xyzw'].slice(0, +t[3]).map(k => `s=f16(s+f16(a.${k}*b.${k}));`).join('')}return s;} ${t} h_normalize(${t} v){return f16(v*h_inversesqrt(h_dot(v,v)));} ${t} h_reflect(${t} i,${t} n){return f16(i-f16(f16(2.*h_dot(n,i))*n));}`))}
void main()`); };
for (const n of ['paint', 'glass']) sh[n] = { v: read(`${tmp}/${n}.vert`) + '', f: half(read(`${tmp}/${n}.frag`) + ''), info: JSON.parse(read(`${tmp}/${n}.json`)) };
// the values that a material has before anybody changes them
function defaults(f) { const t = read(S + f + '.shader') + '', d = {}; for (const m of t.matchAll(/^\s*(?:\[[^\]]*\]\s*)*(_\w+)\s*\(".*?",\s*[^=]*\)\s*=\s*(\([^)]*\)|[-\d.]+)/gm)) d[m[1]] = m[2][0] == '(' ? m[2].slice(1, -1).split(',').map(Number) : [Number(m[2])]; return d; }
const base = { paint: defaults('UZCarPaint'), glass: defaults('UZCarGlass') };
const jobs = JSON.parse(read(jobsFile));
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await b.newPage(); page.on('console', m => { if (!m.text().includes('GPU stall')) console.log('page:', m.text()); }); page.on('pageerror', e => console.log('error:', e.message));
  await page.setContent('<canvas id=c></canvas>');
  await page.evaluate(({ sh }) => {
    const gl = window.gl = document.getElementById('c').getContext('webgl2', { preserveDrawingBuffer: true, antialias: false }); gl.getExtension('EXT_color_buffer_float'); gl.getExtension('OES_texture_float_linear');
    const prog = (v, f) => { const p = gl.createProgram(); for (const [t, s] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]) { const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.log('SHADER', gl.getShaderInfoLog(o)); gl.attachShader(p, o); } gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) console.log('LINK', gl.getProgramInfoLog(p)); return p; };
    window.P = {}; for (const n in sh) P[n] = { p: prog(sh[n].v, sh[n].f), info: sh[n].info };
    P.post = { p: prog('#version 300 es\nout vec2 u;void main(){vec2 q=vec2((gl_VertexID<<1)&2,gl_VertexID&2);u=q;gl_Position=vec4(q*2.-1.,0,1);}', '#version 300 es\nprecision highp float;uniform sampler2D t;in vec2 u;out vec4 o;void main(){vec3 c=texture(t,u).rgb;c=max(c,0.);vec3 k=c*1.0;k=k/(1.+max(k-.76,0.)*.75);o=vec4(pow(clamp(k,0.,1.),vec3(1./2.2)),1);}') };
    window.B = {}; window.T = {};
  }, { sh });
  const cars = new Set(jobs.flatMap(j => [j.car, ...(j.also || []).map(x => x.car)]));
  for (const c of cars) {
    const d = { bin: read(`${meshes}/${c}.bin`).toString('base64'), info: JSON.parse(read(`${meshes}/${c}.json`)), tex: {} };
    for (const t of ['albedo', 'mask']) { d.tex[c + '_' + t] = read(`${meshes}/${c}_${t}.png`).toString('base64'); d.tex['cabin_' + t] = read(`${meshes}/cabin_${t}.png`).toString('base64'); if (fs.existsSync(`${meshes}/${c}_cabin_${t}.png`)) d.tex[c + '_cabin_' + t] = read(`${meshes}/${c}_cabin_${t}.png`).toString('base64'); }
    await page.evaluate(async ({ c, d }) => {
      const raw = Uint8Array.from(atob(d.bin), x => x.charCodeAt(0)), v = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, v); gl.bufferData(gl.ARRAY_BUFFER, raw, gl.STATIC_DRAW); B[c] = { v, info: d.info };
      for (const k in d.tex) { if (T[k]) continue; const im = await createImageBitmap(await (await fetch('data:image/png;base64,' + d.tex[k])).blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none', imageOrientation: 'flipY' }); const t = T[k] = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false); gl.texImage2D(gl.TEXTURE_2D, 0, k.endsWith('albedo') ? gl.SRGB8_ALPHA8 : gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, im); gl.generateMipmap(gl.TEXTURE_2D); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); }
    }, { c, d });
  }
  for (const j of jobs) {
    const { png, note } = await page.evaluate(({ j, base }) => {
      const [w, h] = j.size || [960, 540], cv = gl.canvas; cv.width = w; cv.height = h;
      const ms = gl.createFramebuffer(), rb = gl.createRenderbuffer(), db = gl.createRenderbuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, ms); gl.bindRenderbuffer(gl.RENDERBUFFER, rb); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, 4, gl.RGBA16F, w, h); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, rb); gl.bindRenderbuffer(gl.RENDERBUFFER, db); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, 4, gl.DEPTH_COMPONENT24, w, h); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, db);
      gl.viewport(0, 0, w, h); gl.clearColor(...(j.sky || [.62, .72, .86]), 1); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.frontFace(gl.CW);
      const sub = (a, b) => a.map((x, i) => x - b[i]), nor = a => { const l = Math.hypot(...a); return a.map(x => x / l); }, cr = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], dot = (a, b) => a.reduce((s, x, i) => s + x * b[i], 0);
      const f = nor(sub(j.at || [0, .6, 0], j.eye)), r = nor(cr([0, 1, 0], f)), u = cr(f, r), k = 1 / Math.tan((j.fov || 40) * Math.PI / 360), n = j.near || .05, z = j.far || 200, A = (z + n) / (z - n), E = -2 * z * n / (z - n);
      const V = [[...r, -dot(r, j.eye)], [...u, -dot(u, j.eye)], [...f, -dot(f, j.eye)]], VP = [V[0].map(x => x * k * h / w), V[1].map(x => x * k), V[2].map((x, i) => x * A + (i == 3 ? E : 0)), V[2]], I = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
      const S = { _VP: VP.flat(), _Eye: [...j.eye, 1], _Sun: [...nor(j.sun || [.45, .75, .5]), 0], _SunColor: [...(j.sunColor || [1.9, 1.75, 1.5]), 1], _Sky: [...(j.skyLight || [.55, .66, .85]), 1], _Below: [...(j.ground || [.24, .22, .20]), 1], unity_FogColor: [.7, .8, .9, 1], _TimeOfStub: [0, 0, 0, 0] };
      const car = B[j.car], st = 36;
      const empty = P.empty || (P.empty = gl.createTexture()); gl.activeTexture(gl.TEXTURE2); gl.bindTexture(gl.TEXTURE_2D, empty); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(4)); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
      const draw = (name, shader, tex, model, vals, cull, who = car) => {
        const m = who.info.meshes.findLast(x => x.name == name), q = P[shader]; if (!m) return; gl.useProgram(q.p);
        for (const [ub, vs] of [['Shade', { ...S, _M: model }], ['UnityPerMaterial', { ...base[shader], ...vals }]]) { const d = q.info.ubo[ub]; if (!d) continue; const loc = gl.getUniformLocation(q.p, ub + '[0]') || gl.getUniformLocation(q.p, ub); const size = Math.max(...Object.values(d).map(x => x.offset + (x.type == 'mat4' ? 64 : 16))), a = new Float32Array(Math.ceil(size / 16) * 4); for (const n in d) { const v = vs[n]; if (v === undefined) continue; let e = Array.isArray(v) ? v : [v]; if (e.length == 16) e = e.map((_, i) => e[(i % 4) * 4 + (i >> 2)]); a.set(e.slice(0, d[n].type == 'float' ? 1 : d[n].type == 'vec3' ? 3 : 16), d[n].offset / 4); } if (loc) { const n = gl.getActiveUniform(q.p, [...Array(gl.getProgramParameter(q.p, gl.ACTIVE_UNIFORMS)).keys()].find(i => gl.getActiveUniform(q.p, i).name.startsWith(ub + '['))).size; gl.uniform4fv(loc, a.subarray(0, n * 4)); } }
        gl.bindBuffer(gl.ARRAY_BUFFER, who.v); for (let i = 0; i < 8; i++) gl.disableVertexAttribArray(i); const at = { positionOS: [3, gl.FLOAT, 0, false], normalOS: [3, gl.FLOAT, 12, false], uv: [2, gl.FLOAT, 24, false], color: [4, gl.UNSIGNED_BYTE, 32, true] };
        for (const n in q.info.attributes) { const l = q.info.attributes[n], a = at[n.replace('v.', '')]; gl.enableVertexAttribArray(l); gl.vertexAttribPointer(l, a[0], a[1], a[3], st, a[2]); }
        // every other picture that the shader knows (lamp map, sun maps) gets a place of its own with nothing in it: the car stands alone in the old light
        if (!q.rest) { q.rest = []; for (let i = 0, u = 2; i < gl.getProgramParameter(q.p, gl.ACTIVE_UNIFORMS); i++) { const x = gl.getActiveUniform(q.p, i); if (x.name.startsWith('SPIRV_Cross_Combined') && !/_(Base|Mask)Map/.test(x.name)) q.rest.push([gl.getUniformLocation(q.p, x.name), u++, x.type]); } }
        for (const [l, u, type] of q.rest) { gl.uniform1i(l, u); gl.activeTexture(gl.TEXTURE0 + u); gl.bindTexture(gl.TEXTURE_2D, type == gl.SAMPLER_2D ? empty : null); }
        if (tex) ['albedo', 'mask'].forEach((t, i) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, T[tex + '_' + t]); const l = gl.getUniformLocation(q.p, i ? 'SPIRV_Cross_Combined_MaskMapsampler_BaseMap' : 'SPIRV_Cross_Combined_BaseMapsampler_BaseMap'); if (l) gl.uniform1i(l, i); });
        if (cull == 0) gl.disable(gl.CULL_FACE); else { gl.enable(gl.CULL_FACE); gl.cullFace(gl.BACK); }
        gl.drawArrays(gl.TRIANGLES, m.first, m.count);
      };
      const mat = car.info.info, pl = { _PlateCells: [mat.plateStep.x, mat.plateStep.y, mat.plateCols, mat.plateRows], _PaintColor: [...(j.paint || [.86, .87, .86]), 1] }, val = { ...pl, ...j.values }, hide = new Set(j.hide || []), lv = j.level || 0, all = car.info.meshes.map(x => x.name).filter(x => !hide.has(x) && (/_LOD\d$/.test(x) ? x.endsWith(lv) : !lv));
      gl.disable(gl.BLEND);
      const cab = { _Fill: 2.6, _Dirt: 0, _Glow: 1.2, ...j.cabin };
      for (const n of all) { if (n.includes('Glass')) continue; const c = ['Interior', 'DoorCard', 'SteeringWheel'].includes(n) || n.startsWith('Airbag'), wheel = n.startsWith('Wheel'); draw(n, 'paint', c ? (T[j.car + '_cabin_albedo'] && !n.startsWith('Airbag') ? j.car + '_cabin' : 'cabin') : j.car, (j.move || {})[n] || I, c ? { ...pl, ...cab } : wheel ? pl : val, c || wheel ? 2 : val._Cull); }
      for (const q of j.also || []) for (const n of q.show) draw(n, 'paint', q.car, q.matrix || I, { ...pl, _Fill: 1.3, _Dirt: 0, ...q.values }, q.cull ?? 2, B[q.car]);       // a person, made by ../pose/incar.py
      for (const q of j.pieces || []) for (const n of ['Body_LOD0', 'Door_LOD0']) if (all.includes(n) || q.always) draw(n, 'paint', j.car, q.matrix, { ...val, _Cull: 0, _Back: 1, ...q.values, _Gone: 65535 - (q.parts || [q.part]).reduce((s, p) => s + 2 ** p, 0) }, 0);
      for (const q of j.pieces || []) if (q.lining) draw('Interior', 'paint', T[j.car + '_cabin_albedo'] ? j.car + '_cabin' : 'cabin', q.matrix, { ...pl, ...cab, _Gone: 65535 - 2 ** q.part }, 2);
      gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false);
      for (const n of ['Glass', 'DoorGlass']) if (all.includes(n)) draw(n, 'glass', null, (j.move || {})[n] || I, { ...j.values, ...j.glass, ...(n == 'DoorGlass' ? j.doorGlass : {}) }, (j.glass || {})._Cull);
      for (const q of j.pieces || []) if (q.window) draw('Glass', 'glass', null, q.matrix, { ...j.values, _Gone: 65535 - 2 ** q.window, _Cull: 0, _Back: 1 }, 0);
      gl.depthMask(true); gl.disable(gl.BLEND); gl.disable(gl.CULL_FACE);
      const t = gl.createTexture(), fb = gl.createFramebuffer(); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA16F, w, h, 0, gl.RGBA, gl.HALF_FLOAT, null); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST); gl.bindFramebuffer(gl.FRAMEBUFFER, fb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0);
      gl.bindFramebuffer(gl.READ_FRAMEBUFFER, ms); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, fb); gl.blitFramebuffer(0, 0, w, h, 0, 0, w, h, gl.COLOR_BUFFER_BIT, gl.NEAREST);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.disable(gl.DEPTH_TEST); gl.useProgram(P.post.p); for (let i = 0; i < 8; i++) gl.disableVertexAttribArray(i); gl.drawArrays(gl.TRIANGLES, 0, 3); const e = gl.getError(); if (e) console.log('gl error', e);
      let note = '';
      if (j.report) {
        const a = new Float32Array(w * h * 4); gl.bindFramebuffer(gl.FRAMEBUFFER, fb); gl.readPixels(0, 0, w, h, gl.RGBA, gl.FLOAT, a); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
        let none = 0, over = 0, most = 0, at = []; for (let i = 0; i < w * h; i++) { const m = Math.max(a[4 * i], a[4 * i + 1], a[4 * i + 2]), bad = !(a[4 * i] + a[4 * i + 1] + a[4 * i + 2] < 1e9); if (bad) none++; else { if (m > j.report) over++; if (m > most) most = m; } if ((bad || m > j.report) && at.length < 6) at.push([i % w, h - 1 - (i / w | 0)]); }
        note = `no number ${none}, brighter than ${j.report}: ${over}, brightest ${most.toFixed(1)}${at.length ? ', at ' + at.map(x => x.join('/')).join(' ') : ''}`;
      }
      for (const x of [ms, fb]) gl.deleteFramebuffer(x); for (const x of [rb, db]) gl.deleteRenderbuffer(x); gl.deleteTexture(t);
      return { png: j.quiet ? '' : cv.toDataURL('image/png').split(',')[1], note };
    }, { j, base });
    if (note) console.log(j.name + ': ' + note);
    if (png) { fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(path.join(out, j.name + '.png'), Buffer.from(png, 'base64')); }
  }
  await b.close(); fs.rmSync(tmp, { recursive: true });
})();
