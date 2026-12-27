Texture2D src : register(t0);
SamplerState smp : register(s0);
cbuffer P : register(b0) {
  float2 size; float2 srcSize;
  float2 srcOffset; float strength; float bezel;
  float blur; float tint; float highlight; float hasSource;
  float merge; float count; float lensRadius; float lensAmount;
  float4 lens;          // x, y, largeur, hauteur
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
float4 PS(float4 pos : SV_Position) : SV_Target {
  float2 p = pos.xy;
  float d = field(p);
  float alpha = saturate(0.5 - d);
  if (alpha <= 0) return 0;
  float2 e = float2(1, 0);
  float2 n = float2(field(p + e.xy) - field(p - e.xy), field(p + e.yx) - field(p - e.yx));
  n /= max(length(n), 1e-4);
  float t = saturate(1 + d / bezel);
  float2 q = p - n * strength * t * t;

  // Bulle de survol : une seconde lentille posee dans la barre.
  float inLens = 0, lensRim = 0;
  if (lensAmount > 0) {
    float dl = box(p, lens, lensRadius);
    inLens = saturate(0.5 - dl) * lensAmount;
    float2 nl = float2(box(p + e.xy, lens, lensRadius) - box(p - e.xy, lens, lensRadius),
                       box(p + e.yx, lens, lensRadius) - box(p - e.yx, lens, lensRadius));
    nl /= max(length(nl), 1e-4);
    float tl = saturate(1 + dl / (bezel * 0.6));
    q -= nl * strength * 0.7 * tl * tl * inLens;
    lensRim = saturate(1 - abs(dl + 1.0) / 1.5) * lensAmount;
  }
  q += srcOffset;
  float3 col = float3(0.13, 0.14, 0.17);
  if (hasSource > 0.5) {
    col = pick(q);
    if (blur > 0) {
      [unroll] for (int i = 0; i < 12; i++) {
        float a = i * 2.39996, r = sqrt((i + 0.5) / 12.0) * blur;
        col += pick(q + r * float2(cos(a), sin(a)));
      }
      col /= 13;
    }
  }
  col = lerp(col, 1, saturate(tint + inLens * 0.12));
  float rim = saturate(1 - abs(d + 1.0) / 1.5);
  float light = 0.35 + 0.65 * pow(abs(dot(n, normalize(float2(-0.6, -0.8)))), 2);
  col = lerp(col, 1, saturate(rim * light + lensRim * 0.5) * highlight);
  return float4(col * alpha, alpha);
}
// Luminosite moyenne sous rects[0], sur 64 points.
float4 LumPS(float4 pos : SV_Position) : SV_Target {
  float3 s = 0;
  for (int y = 0; y < 4; y++) for (int x = 0; x < 16; x++)
    s += pick(rects[0].xy + rects[0].zw * float2((x + 0.5) / 16, (y + 0.5) / 4) + srcOffset);
  return float4(dot(s / 64, float3(0.299, 0.587, 0.114)).xxx, 1);
}
