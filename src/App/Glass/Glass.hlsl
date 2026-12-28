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
float4 shade(float2 p) {
  float2 w = float2(p.x, p.y + lift(p));
  float d = field(w), alpha = saturate(0.5 - d);
  // Ombre douce autour du verre, pour qu'il se detache d'une page blanche.
  float under = 0;
  if (alpha < 1 && shadow > 0) { float s = saturate(1 - max(field(w - float2(0, 2 * unit)), 0) / (14 * unit)); under = s * s * shadow; }
  if (alpha <= 0) { float s = glow.a > 0 ? saturate(1 - max(d, 0) / (13 * unit)) : 0, g = s * s * 0.6 * glow.a; return float4(glow.rgb * g, max(under, g)); }
  float2 e = float2(1, 0);
  float2 n = float2(field(w + e.xy) - field(w - e.xy), field(w + e.yx) - field(w - e.yx));
  n /= max(length(n), 1e-4);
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
  col = lerp(col, glow.rgb, saturate(saturate(1 + d / (7 * unit)) * 0.35 + rim) * glow.a);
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
