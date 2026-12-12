// Shared straight-alpha surface for the intact shield and the pieces it sheds.
vec4 sraBarrierSurface(vec4 surface, float coverage, float rim, float fill, float crest, float arc, float flash)
{
    float light = clamp(0.74*flash + 0.50*crest + arc, 0.0, 1.0);
    float intensity = (0.13+0.23*rim)*fill + 0.60*crest + 0.85*arc + 0.80*flash;
    float alpha = surface.a * coverage * min(1.0, intensity / 0.89);
    return vec4(mix(surface.rgb, vec3(1.0), 0.86*light), alpha);
}
