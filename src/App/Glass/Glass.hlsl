Texture2D src : register(t0);
SamplerState smp : register(s0);
cbuffer P : register(b0) {
  float2 size; float2 srcSize;
  float2 srcOffset; float strength; float bezel;
  float blur; float tint; float highlight; float hasSource;
  float merge; float count; float theme; float contrast; // theme : 0 textes blancs, 1 textes noirs
  float shadow; float unit; float waveTop; float waveFrom; // vagues : au-dessous de waveTop, a partir de waveFrom
  float4 rects[8];
  float4 radii[8];
  float4 waves[4]; // distance parcourue, hauteur, largeur
  float4 ripple;   // hauteur, frequence, phase
  float4 color;    // teinte du verre et sa force
  float4 glow;     // lueur des bords et sa force
  float4 rimA0; float4 rimB0; float4 rimA1; float4 rimB1; // contours : couleurs d'avant et d'apres ; a : force, phase, distance de la vague, origine
  float4 track; float4 done; float4 shine;                              // progression : lecteur ; part ecoulee et force
};
float4 VS(uint id : SV_VertexID) : SV_Position {
  float2 uv = float2((id << 1) & 2, id & 2);
  return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}
float box(float2 p, float4 r, float rad) {
  float2 h = r.zw * 0.5;
  float2 q = abs(p - r.xy - h) - h + rad;
  return min(max(q.x, q.y), 0) + length(max(q, 0)) - rad;
}
float join(float a, float b) {
  if (merge <= 0) return min(a, b);
  float h = max(merge - abs(a - b), 0) / merge;
  return min(a, b) - h * h * merge * 0.25;
}
float field(float2 p) {
  float d = 1e5;
  for (int i = 0; i < (int)count; i++) d = join(d, box(p, rects[i], radii[i].x));
  return d;
}
// Les vagues soulevent la barre et ses gouttes, pas les panneaux au-dessus.
float lift(float2 p) {
  float s = 0, x = abs(p.x - waveFrom);
  for (int i = 0; i < 4; i++) if (waves[i].y != 0) { float d = (x - waves[i].x) / waves[i].z; s += waves[i].y * exp(-d * d); }
  if (ripple.x > 0) s += ripple.x * sin(x * ripple.y - ripple.z);
  return s * smoothstep(waveTop - 26 * unit, waveTop - 14 * unit, p.y);
}
float3 pick(float2 q) { return src.SampleLevel(smp, q / srcSize, 0).rgb; }
// Ramene la luminosite du verre dans une plage ou le texte reste lisible, sans changer la teinte.
float3 readable(float3 col) {
  float y = dot(col, float3(0.299, 0.587, 0.114)), v = lerp(y, 1 - y, theme);
  float w = v < 0.24 ? v : 0.24 + (v - 0.24) * 0.22;   // plafond : 0,41
  w += 0.08 * saturate(1 - v / 0.24);                   // plancher : le noir et le blanc purs se detachent
  float to = lerp(y, lerp(w, 1 - w, theme), contrast);
  return to < y ? col * to / max(y, 1e-3) : lerp(col, 1, (to - y) / max(1 - y, 1e-3));
}
// Couleur et force des bords : le theme, ou les deux couleurs de la pochette qui tournent autour de la barre.
float4 edge(float2 p) {
  float f = rimA0.a; if (f <= 0) return glow;
  float2 c = (p - rects[0].xy) / rects[0].zw - 0.5;
  float g = 0.5 + 0.5 * sin(atan2(c.y, c.x + 1e-5) + rimB0.a), k = smoothstep(-40 * unit, 40 * unit, rimA1.a - abs(p.x - rimB1.a));
  float3 r = lerp(lerp(rimA0.rgb, rimB0.rgb, g), lerp(rimA1.rgb, rimB1.rgb, g), k); float a = max(glow.a, f);
  return float4(lerp(glow.rgb, r, f / a), a);
}
// Place le long du contour d'une pilule, de 0 a 1, depuis le milieu du haut et dans le sens des aiguilles.
float along(float2 p, float4 r) {
  const float PI = 3.14159265; float h = r.w * 0.5, l = max(r.z * 0.5 - h, 0), all = 4 * l + 2 * PI * h, s; float2 c = p - r.xy - r.zw * 0.5;
  if (c.x > l) s = l + atan2(c.x - l, -c.y) * h;
  else if (c.x < -l) s = 3 * l + PI * h + atan2(-l - c.x, c.y) * h;
  else if (c.y < 0) s = c.x >= 0 ? c.x : all + c.x;
  else s = l + PI * h + l - c.x;
  return s / all;
}
float4 shade(float2 p) {
  float2 w = float2(p.x, p.y + lift(p));
  float d = field(w), alpha = saturate(0.5 - d); float4 halo = 0; bool border = d > -max(bezel, 9 * unit) - 2;
  [branch] if (border && d < 14 * unit) halo = edge(w);
  // Ombre douce autour du verre, pour qu'il se detache d'une page blanche.
  float under = 0;
  [branch] if (d < 18 * unit && alpha < 1 && shadow > 0) { float s = saturate(1 - max(field(w - float2(0, 2 * unit)), 0) / (14 * unit)); under = s * s * shadow; }
  if (alpha <= 0) { float s = halo.a > 0 ? saturate(1 - max(d, 0) / (13 * unit)) : 0, g = s * s * 0.6 * halo.a; return float4(halo.rgb * g, max(under, g)); }
  float2 e = float2(1, 0);
  // Au milieu du verre, rien n'est devie : le sens du bord ne sert pas.
  float2 n = 0;
  [branch] if (border) { n = float2(field(w + e.xy) - field(w - e.xy), field(w + e.yx) - field(w - e.yx)); n /= max(length(n), 1e-4); }
  float t = saturate(1 + d / bezel);
  float2 q = p - n * strength * t * t;
  float squeeze = -2 * strength * t / bezel;           // etirement du fond le long de n

  q += srcOffset;
  float3 col = float3(0.13, 0.14, 0.17);
  if (hasSource > 0.5) {
    // Chaque point couvre toute la surface d'ecran que le pixel resume : ni escaliers ni scintillement.
    col = 0;
    [unroll] for (int i = 0; i < 16; i++) {
      float a = i * 2.39996, r = sqrt((i + 0.5) / 16.0) * blur;
      float2 o = frac(float2(0.5, 0.5) + i * float2(0.7548777, 0.5698403)) - 0.5;
      float2 f = o + n * dot(o, n) * squeeze;
      col += pick(q + f * (blur > 0 ? 1 : 0) + r * float2(cos(a), sin(a)));
    }
    col /= 16;
  }
  col = readable(lerp(lerp(col, 1, tint), color.rgb, color.a));
  float rim = saturate(1 - abs(d + 1.0) / 1.5);
  float light = 0.35 + 0.65 * pow(abs(dot(n, normalize(float2(-0.6, -0.8)))), 2);
  col = lerp(col, 1, saturate(rim * light) * highlight);
  col *= 1 - theme * contrast * 0.22 * rim;
  col = lerp(col, halo.rgb, saturate(saturate(1 + d / (7 * unit)) * 0.35 + rim) * halo.a);
  [branch] if (done.y > 0 && border) {
    float b = box(w, track, track.w * 0.5), band = saturate(0.5 + 1.6 * unit - abs(b + 1.9 * unit)), on = saturate((done.x - along(w, track)) * track.z * 1.2 + 0.5);
    col = lerp(col, lerp(1 - theme, halo.rgb, rimA0.a > 0 ? 0.4 : 0), band * lerp(0.16, 1, on) * done.y);
  }
  // Reflet de la souris : une lumiere douce glisse le long du bord.
  [branch] if (shine.w > 0 && border) { float2 m = p - shine.xy; float g = shine.w * exp(-dot(m, m) / (2 * shine.z * shine.z)); col = lerp(col, 1, saturate(g * (rim + 0.3 * pow(saturate(1 + d / (9 * unit)), 2)))); }
  return float4(col * alpha, alpha + under * (1 - alpha));
}
#ifdef REFERENCE
// Rendu de comparaison, lent : 64 echantillons par pixel.
float4 PS(float4 pos : SV_Position) : SV_Target {
  float4 s = 0;
  [loop] for (int i = 0; i < 64; i++) s += shade(pos.xy + (float2(i % 8, i / 8) + 0.5) / 8 - 0.5);
  return s / 64;
}
#else
float4 PS(float4 pos : SV_Position) : SV_Target { return shade(pos.xy); }
#endif
// Luminosite moyenne sous rects[0], sur 64 points.
float4 LumPS(float4 pos : SV_Position) : SV_Target {
  float3 s = 0;
  for (int y = 0; y < 4; y++) for (int x = 0; x < 16; x++)
    s += pick(rects[0].xy + rects[0].zw * float2((x + 0.5) / 16, (y + 0.5) / 4) + srcOffset);
  return float4(dot(s / 64, float3(0.299, 0.587, 0.114)).xxx, 1);
}
