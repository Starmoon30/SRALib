#version 450

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } camera;
layout(location = 0) out vec2 local;
layout(location = 1) flat out vec3 contact; // local origin.xy and outer fade radius
layout(set = 2, binding = 0) uniform MaterialUniforms
{
    vec4 _MainTex_ST;
    vec4 _Frame;
    vec4 _Hit;
    vec4 _Wave;
    vec4 _Shape;
    vec4 _Surface;
} u;
layout(set = 2, binding = 1) uniform sampler2D _MainTex;

#include "SRA_BarrierFrameMask.glsl"

vec2 impactOrigin()
{
    vec2 dir = u._Hit.xy;
    float axis = max(abs(dir.x), abs(dir.y));
    if (axis > 0.001)
    {
        vec2 border = dir / axis;
        for (int i = 24; i > 0; --i)
        {
            vec2 p = border * (float(i) / 24.0);
            if (maskAt(p) > 0.45) return p;
        }
    }
    return vec2(0.0);
}

float coverageRadius(vec2 origin)
{
    // Estimate the requested percentile of distance over opaque pixels, not over the
    // transparent atlas quad. This runs on its four vertices, not per fragment.
    const int grid = 20, bins = 32;
    float weights[bins];
    for (int b = 0; b < bins; ++b) weights[b] = 0.0;
    float binWidth = length(vec2(1.0) + abs(origin)) / float(bins);
    float total = 0.0;
    for (int y = 0; y < grid; ++y)
    for (int x = 0; x < grid; ++x)
    {
        vec2 stagger = (vec2(y & 1, x & 1) - 0.5) * 0.5;
        vec2 p = (vec2(x, y) + 0.5 + stagger) * (2.0 / float(grid)) - 1.0;
        float weight = smoothstep(0.12, 0.8, maskAt(p));
        int b = min(int(distance(p, origin) / binWidth), bins - 1);
        weights[b] += weight;
        total += weight;
    }
    float remaining = total * u._Shape.x;
    float outerRadius = max(0.01, u._Shape.z);
    for (int b = 0; b < bins; ++b)
    {
        if (weights[b] <= 0.0) continue;
        outerRadius = (float(b + 1) * binWidth) + 0.7 * u._Shape.z;
        if (remaining <= weights[b])
            return max(0.001, (float(b) + remaining / weights[b]) * binWidth + 0.7 * u._Shape.z);
        remaining -= weights[b];
    }
    return outerRadius; // Also handles rounding at 100% coverage.
}

void main()
{
    // Vanilla pawn atlas meshes cover [-1, 1] in both map axes.
    local = inPosition.xz;
    vec2 origin = impactOrigin();
    contact = vec3(origin, coverageRadius(origin));
    gl_Position = camera.ViewProj * push.modelMatrix * vec4(inPosition, 1.0);
}
