#version 450

#include "SRA_BarrierSurface.glsl"

layout(location = 0) in vec2 local;
layout(location = 1) flat in vec3 contact;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _MainTex_ST; // @default = vec4(0.0, 0.0, 1.0, 1.0)
    vec4 _Frame;
    vec4 _Hit;  // local source direction, phase, damage fraction (square root)
    vec4 _Wave; // age, single wave duration, layer interval, flash duration (ticks)
    vec4 _Shape; // silhouette coverage, feather fraction, outset, layers
    vec4 _Surface; // surface RGB and peak opacity
} u;
layout(set = 2, binding = 1) uniform sampler2D _MainTex; // @vertex

#include "SRA_BarrierFrameMask.glsl"

void main()
{
    vec2 delta = local - contact.xy;
    float d = length(delta);
    float aa = max(0.012, fwidth(d));
    float envelope = u._Shape.y > 0.0
        ? 1.0 - smoothstep((1.0 - u._Shape.y) * contact.z, contact.z, d)
        : 1.0 - step(contact.z, d);
    if (envelope <= 0.0) discard;
    float body = maskAt(local);
    float shell = body;
    for (int i = 0; i < 8 && u._Shape.z > 0.0; ++i)
    {
        float a = 0.78539816 * float(i);
        shell = max(shell, maskAt(local + u._Shape.z * vec2(cos(a), sin(a))));
    }
    shell = smoothstep(0.12, 0.8, shell);
    if (shell < 0.01) discard;
    float rim = shell * (1.0 - smoothstep(0.12, 0.8, body));

    float theta = atan(delta.y, delta.x + 0.00001);
    float phase = u._Hit.z;
    float shape = 1.0 + 0.075*cos(2.0*theta + phase) + 0.085*sin(3.0*theta - phase)
                      + 0.045*cos(5.0*theta - phase);
    float flash = u._Wave.w > 0.0 ? (1.0 - smoothstep(0.0, u._Wave.w, u._Wave.x)) * exp(-32.0*d*d) : 0.0;
    float fill = 0.0, crest = 0.0, arc = 0.0;
    for (int i = 0; i < int(u._Shape.w); ++i)
    {
        float t = (u._Wave.x - float(i)*u._Wave.z) / u._Wave.y;
        if (t < 0.0 || t >= 1.0) continue;
        float k = min(1.0, t / 0.9);
        float reach = mix(0.055, mix(1.18, 1.75, u._Hit.w), k*(2.0-k)) * shape;
        float fade = (1.0 - smoothstep(0.0, 1.0, t)) / (1.0 + 0.4*float(i));
        fill += fade * (1.0 - smoothstep(0.75*reach, reach+aa, d));
        crest += fade * (1.0 - smoothstep(0.018, 0.085+aa, abs(d-0.75*reach)));
        float noise = sin(13.0*theta+phase+t*5.0) + 0.42*sin(37.0*theta-phase);
        float strip = abs(d - 0.90*reach - min(reach, 0.5)*0.055*noise);
        arc += fade * (1.0 - smoothstep(0.0, aa+0.012, strip))
                    * smoothstep(-0.35, 0.6, sin(7.0*theta+phase-t*4.0));
    }
    outColor = sraBarrierSurface(u._Surface, shell * envelope, rim, fill, crest, arc, flash);
}
