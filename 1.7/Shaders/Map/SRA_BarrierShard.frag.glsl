#version 450

#include "SRA_BarrierSurface.glsl"
#ifdef INSTANCED
#include "InstanceTransforms.glsl"
#include "InstanceColors.glsl"
#endif

layout(location = 0) in float rim;
layout(location = 1) flat in float facet;
layout(location = 2) flat in vec4 vInstColor;
layout(location = 0) out vec4 outColor;
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _Color; // @color @default = vec4(1.0, 1.0, 1.0, 1.0)
} u;

void main()
{
#ifdef INSTANCED
    vec4 surface = vInstColor;
#else
    vec4 surface = u._Color;
#endif
    float aa = clamp(fwidth(rim), 0.015, 0.30);
    float edge = smoothstep(0.90-aa, 1.0, rim);
    float coverage = 1.0 - smoothstep(1.0-aa, 1.0, rim);
    outColor = sraBarrierSurface(surface, coverage, edge, 1.0, facet, 0.65*edge, 0.0);
}
