Texture2D src : register(t0);
SamplerState smp : register(s0);
cbuffer P : register(b0) {
  float2 size; float2 srcSize;
  float2 srcOffset; float strength; float bezel;
  float blur; float tint; float highlight; float hasSource;
  float merge; float count; float lensRadius; float lensAmount;
  float4 lens;          // x, y, largeur, hauteur
  float theme; float contrast; float shadow; float unit; // theme : 0 textes blancs, 1 textes noirs
  float4 rects[8];
  float4 radii[8];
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
  float d = field(p), alpha = saturate(0.5 - d);
  // Ombre douce autour du verre, pour qu'il se detache d'une page blanche.
  float under = 0;
  if (alpha < 1 && shadow > 0) { float s = saturate(1 - max(field(p - float2(0, 2 * unit)), 0) / (14 * unit)); under = s * s * shadow; }
  if (alpha <= 0) return float4(0, 0, 0, under);
  float2 e = float2(1, 0);
  float2 n = float2(field(p + e.xy) - field(p - e.xy), field(p + e.yx) - field(p - e.yx));
  n /= max(length(n), 1e-4);
  float t = saturate(1 + d / bezel);
  float2 q = p - n * strength * t * t;
  float squeeze = -2 * strength * t / bezel;           // etirement du fond le long de n

  // Bulle de survol : une seconde lentille, sans deformation a son contour pour rester lisse.
  float inLens = 0, lensRim = 0, lensSqueeze = 0; float2 nl = 0;
  if (lensAmount > 0) {
    float dl = box(p, lens, lensRadius);
    inLens = saturate(0.5 - dl) * lensAmount;
    nl = float2(box(p + e.xy, lens, lensRadius) - box(p - e.xy, lens, lensRadius),
                box(p + e.yx, lens, lensRadius) - box(p - e.yx, lens, lensRadius));
    nl /= max(length(nl), 1e-4);
    float lb = bezel * 0.9, tl = dl < 0 ? saturate(1 + dl / lb) : 0, k = tl * (1 - tl), amp = strength * 0.45 * lensAmount;
    q -= nl * amp * 16 * k * k;
    lensSqueeze = -amp * 32 * k * (1 - 2 * tl) / lb;
    lensRim = saturate(1 - abs(dl + 1) / 1.75) * lensAmount;
  }
  q += srcOffset;
  float3 col = float3(0.13, 0.14, 0.17);
  if (hasSource > 0.5) {
    // Chaque point couvre toute la surface d'ecran que le pixel resume : ni escaliers ni scintillement.
    col = 0;
    [unroll] for (int i = 0; i < 16; i++) {
      float a = i * 2.39996, r = sqrt((i + 0.5) / 16.0) * blur;
      float2 o = frac(float2(0.5, 0.5) + i * float2(0.7548777, 0.5698403)) - 0.5;
      float2 f = o + n * dot(o, n) * squeeze; f += nl * dot(f, nl) * lensSqueeze;
      col += pick(q + f * (blur > 0 ? 1 : 0) + r * float2(cos(a), sin(a)));
    }
    col /= 16;
  }
  col = readable(lerp(col, 1, tint));
  col = lerp(col, 1 - theme, inLens * lerp(0.07, 0.06, theme));
  float rim = saturate(1 - abs(d + 1.0) / 1.5);
  float light = 0.35 + 0.65 * pow(abs(dot(n, normalize(float2(-0.6, -0.8)))), 2);
  col = lerp(col, 1, saturate(rim * light + lensRim * 0.5) * highlight);
  col *= 1 - theme * contrast * 0.22 * saturate(max(rim, lensRim));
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
