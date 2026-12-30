#ifdef VERTEX
#version 150
uniform vec4 _DnSheet;       // xy: 1 (the sheet as large as the screen), z: its depth, w: 1
in vec3 in_POSITION0;
out vec2 vs_TEXCOORD0;
void main()
{
    // One triangle that covers the whole screen, given in the screen's own coordinates (-1 to 1 each way).
    gl_Position = vec4(in_POSITION0.xy * _DnSheet.xy, _DnSheet.z, _DnSheet.w);
    vs_TEXCOORD0 = in_POSITION0.xy * 0.5 + 0.5;
}
#endif
#ifdef FRAGMENT
#version 150
// The way each surface faces, put into the picture Unity keeps of it for the darkening of creases where the game's own
// drawing of it left none (Keystone's TUFX companion, TufxFilm.cs, sets it going on a camera that keeps such a picture).
//
// Unity's post-processing darkens creases (its "scalable ambient obscurance", the kind a graphics card without compute
// shaders gets: the game's OpenGL on a Mac) by looking round each pixel for what stands in front of the surface there, and
// which way the surface faces it takes from a picture of depths and facings that Unity draws by drawing everything again
// with a shader of its own. That drawing takes only what says what kind of thing it is, and the game's ground does not:
// where the ground is, the picture keeps what it was cleared to, a surface facing straight at the camera. Flat ground seen
// that way stands up in front of itself, and the near ground was darkened, out to where Unity's own allowance for distance
// gave out, some seventy metres off, in a straight line across the picture. So, after that picture is made and before the
// darkening reads it: where it holds nothing but something was drawn there (the game's depth picture says so), the way
// that surface faces is worked out from the depths round it, and put in, packed as Unity packs it.
uniform vec4 _ZBufferParams;
uniform vec4 _ProjectionParams;
uniform vec4 _DnProj;        // x, y: the camera's projection, its scale across and up ([0][0], [1][1]); z, w: how far off its middle it is ([0][2], [1][2])
uniform vec4 _DnTexel;       // xy: one pixel, as a part of the picture; z: 1 if depths run backwards (nearest is 1)
uniform sampler2D _DnCopy;   // the picture of depths and facings as Unity made it
uniform sampler2D _CameraDepthTexture;
in vec2 vs_TEXCOORD0;
out vec4 SV_Target0;

// (how far off along the camera's axis, m)
float eyeAt(vec2 uv)
{
    float z = textureLod(_CameraDepthTexture, uv, 0.0).r;
    return 1.0 / (_ZBufferParams.z * z + _ZBufferParams.w);
}

// (the place in the camera's own axes, which look down -z, as Unity's facings are given)
vec3 placeAt(vec2 uv, float d)
{
    vec2 c = (uv * 2.0 - 1.0 - _DnProj.zw) / _DnProj.xy;
    return vec3(c * d, -d);
}

void main()
{
    vec2 uv = vs_TEXCOORD0;
    vec4 kept = textureLod(_DnCopy, uv, 0.0);
    // (the depth it holds, as Unity packs it, in two eight-bit halves: the whole of the camera's range where nothing was drawn)
    float keptDepth = dot(kept.zw, vec2(1.0, 1.0 / 255.0));
    float z = textureLod(_CameraDepthTexture, uv, 0.0).r;
    bool nothing = _DnTexel.z > 0.5 ? z <= 0.0 : z >= 1.0;
    if (keptDepth < 0.999 || nothing)
    {
        SV_Target0 = kept;
        return;
    }
    float d = 1.0 / (_ZBufferParams.z * z + _ZBufferParams.w);
    vec3 p = placeAt(uv, d);
    // The way it faces, from the two nearest places across and up: on each side the one nearer in depth, so that an edge
    // (the ground behind a craft, the sky beyond a ridge) is not taken for a slope.
    vec2 dx = vec2(_DnTexel.x, 0.0), dy = vec2(0.0, _DnTexel.y);
    float dl = eyeAt(uv - dx), dr = eyeAt(uv + dx), dd = eyeAt(uv - dy), du = eyeAt(uv + dy);
    vec3 across = abs(dr - d) < abs(d - dl) ? placeAt(uv + dx, dr) - p : p - placeAt(uv - dx, dl);
    vec3 up = abs(du - d) < abs(d - dd) ? placeAt(uv + dy, du) - p : p - placeAt(uv - dy, dd);
    vec3 n = cross(across, up);
    float size = length(n);
    n = size > 1e-12 ? n / size : vec3(0.0, 0.0, 1.0);
    if (dot(n, -p) < 0.0) n = -n;
    // (Unity's packing: the facing by a stereographic projection, scaled by 1.7777; the depth as a part of the camera's range)
    vec2 facing = n.xy / max(n.z + 1.0, 1e-3) / 1.7777 * 0.5 + 0.5;
    float part = clamp(d * _ProjectionParams.w, 0.0, 0.99);
    vec2 depth = fract(vec2(1.0, 255.0) * part);
    depth.x -= depth.y / 255.0;
    SV_Target0 = vec4(facing, depth);
}
#endif
