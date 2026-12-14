float maskAt(vec2 p)
{
    // Samples beyond the silhouette frame are transparent, not stretched border pixels.
    if (any(greaterThan(abs(p), vec2(1.0)))) return 0.0;
    vec2 halfTexel = 0.5 / vec2(textureSize(_MainTex, 0));
    vec2 uv = clamp(0.5 + 0.5 * p, halfTexel, 1.0 - halfTexel);
    return textureLod(_MainTex, uv * u._MainTex_ST.zw + u._MainTex_ST.xy, 0.0).a;
}

