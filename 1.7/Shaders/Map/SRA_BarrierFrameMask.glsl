float maskAt(vec2 p)
{
    // Leave half a texel inside this frame; never sample another pawn.
    vec2 halfTexel = 0.5 / (vec2(textureSize(_MainTex, 0)) * u._Frame.zw);
    vec2 uv = u._Frame.xy + u._Frame.zw * clamp(0.5 + 0.5 * p, halfTexel, 1.0 - halfTexel);
    return textureLod(_MainTex, uv * u._MainTex_ST.zw + u._MainTex_ST.xy, 0.0).a;
}

