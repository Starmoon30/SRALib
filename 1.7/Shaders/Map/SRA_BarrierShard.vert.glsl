#version 450

#ifdef INSTANCED
#include "InstanceTransforms.glsl"
#include "InstanceColors.glsl"
#endif

layout(location = 0) in vec3 inPosition; // @vertex Position required
layout(location = 3) in vec4 inUv0; // @vertex TexCoord0 required
layout(push_constant) uniform Push { mat4 modelMatrix; } push;
layout(set = 0, binding = 0) uniform VertexUniforms { mat4 ViewProj; } camera;
layout(location = 0) out float rim;
layout(location = 1) flat out float facet;
layout(location = 2) flat out vec4 vInstColor;

uint hash(uint x)
{
    x ^= x >> 16; x *= 0x7feb352du;
    x ^= x >> 15; x *= 0x846ca68bu;
    return x ^ (x >> 16);
}

float unit(uint x) { return float(hash(x) >> 8) / 16777216.0; }

void main()
{
#ifdef INSTANCED
    mat4 model = instanceTransforms[gl_InstanceIndex];
    vInstColor = instanceColors[gl_InstanceIndex];
#else
    mat4 model = push.modelMatrix;
    vInstColor = vec4(1.0);
#endif
    uint seed = hash(floatBitsToUint(model[1].y));
    int sides = 3 + int(seed & 3u);
    int face = int(inUv0.y);
    int corner = int(inUv0.x);
    vec2 pos = vec2(0.0);
    rim = 0.0;
    if (face < sides && corner >= 0)
    {
        uint i = uint(corner % sides);
        float angle = (float(i) + 0.38*(unit(seed + 2u*i + 1u)-0.5)) * 6.2831853 / float(sides);
        float radius = mix(0.31, 0.49, unit(seed + 2u*i + 2u));
        pos = radius * vec2(cos(angle) * mix(0.46, 1.0, unit(seed + 20u)), sin(angle));
        rim = 1.0;
    }
    facet = mix(0.15, 0.80, unit(seed + 31u + uint(face)));
    gl_Position = camera.ViewProj * model * vec4(pos.x, inPosition.y, pos.y, 1.0);
}
