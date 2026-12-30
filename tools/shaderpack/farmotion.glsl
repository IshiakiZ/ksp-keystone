#ifdef VERTEX
#version 150
uniform vec4 _FmSheet;       // xy: 1 (the sheet as large as the screen), z: its depth, w: 1
in vec3 in_POSITION0;
out vec2 vs_TEXCOORD0;
void main()
{
    // One triangle that covers the whole screen, given in the screen's own coordinates (-1 to 1 each way).
    gl_Position = vec4(in_POSITION0.xy * _FmSheet.xy, _FmSheet.z, _FmSheet.w);
    vs_TEXCOORD0 = in_POSITION0.xy * 0.5 + 0.5;
}
#endif
#ifdef FRAGMENT
#version 150
// How far what lies beyond the near camera has moved across the picture since the last frame, written into the game's picture
// of how far each pixel has moved (its motion vectors), which a smoothing between frames goes by (TUFX's temporal
// antialiasing, on the flight's near camera), and Keystone's lens when it smears.
//
// The game draws that picture from the near camera's own solid things alone. Where the game draws its scene with two cameras
// (OpenGL: the near one to 400 m, the far one from there on), everything the far camera drew is not in it: the ground beyond
// 400 m, the sea, the clouds and the sky were all taken for things on the near camera's farthest plane, 400 m off. With the
// camera still that is no matter. Climbing at 300 m/s, a frame's five metres move a place 400 m off some eight pixels on a
// picture 720 lines tall (seventeen at 600 m/s), and the sea 2 to 20 km off a pixel or two or a fraction of one: the
// smoothing fetched each pixel's past from as far from where it was, threw it out as not like the pixels round about, and
// showed the frame as drawn, shaken as it shakes the near camera in eight places in turn. The sea between the clouds at 14-16 km swung by up to 117 of 255 from one frame to the
// next in that pattern, and with the smoothing put to another kind it did not (the main chat's films, 2026-10-18). And the
// sea, which is see-through and drawn after the solid things, is not in it on either camera: with one camera (Direct3D) its
// pixels were given the motion of the bottom under it.
//
// So, for each pixel, the nearest of: the near camera's own solid thing there (whose motion the game has, and which is left
// as it is), the far camera's (from its depths, kept as it drew them), the sea (the sphere of the sea's level: its waves
// are metres where the distances are kilometres), and, where a mod hands them over, clouds that hide most of what is
// behind them; each taken as fixed to the planet (where it was a frame ago: as far back as the planet has moved and turned
// in the scene since, which is how far the game moved the world under a craft that flies fast, at each of its steps), and
// where there is nothing at all, the sky, which only the camera's own turning moves.
uniform vec4 _FmLook;        // x, y: the camera's projection without the smoothing's shake, its scale across and up ([0][0], [1][1]); z, w: how far off its middle it is ([0][2], [1][2])
uniform vec4 _FmRight;       // the camera's three axes in the scene (units): to its right, up, and the way it looks
uniform vec4 _FmUp;
uniform vec4 _FmAhead;
uniform vec4 _FmNearZ;       // x, y: what turns the near camera's depth d into how far ahead along its axis a thing is, 1 / (x d + y); z: 1 where there is a far camera; w: 1 if depths run backwards (nearest 1, nothing 0)
uniform vec4 _FmFarZ;        // x, y: the same for the far camera's depth
uniform vec4 _FmNowX;        // rows 0, 1 and 3 of what takes a place, given from the camera, to the picture now (its projection without the shake, times its turn)
uniform vec4 _FmNowY;
uniform vec4 _FmNowW;
uniform vec4 _FmWasX;        // and the same a frame ago, from where the camera was then
uniform vec4 _FmWasY;
uniform vec4 _FmWasW;
uniform vec4 _FmGoesX;       // where a place fixed to the planet, given from the camera now, was a frame ago, given from the camera then: rows of the planet's turn since (xyz) and of its move from the camera's (w)
uniform vec4 _FmGoesY;
uniform vec4 _FmGoesZ;
uniform vec4 _FmSea;         // xyz: the planet's middle, from the camera (m); w: the radius of its sea's level (nothing: no sea)
uniform vec4 _FmSeaAt;       // x: how high the camera is above the sea's level (m; under it, less than nothing); y: (testing) 1 writes every pixel, the near camera's own solid things too; z: how far ahead along the camera's axis the game writes the motion of what moves (m; nothing: as far as it sees)
uniform vec4 _FmCraftA;      // the crafts farther off than that, four at the most: xyz: where, from the camera; w: how far it reaches round that place (nothing: none)
uniform vec4 _FmCraftB;
uniform vec4 _FmCraftC;
uniform vec4 _FmCraftD;
uniform vec4 _FmWentA;       // and how far each has gone against the camera since the last frame
uniform vec4 _FmWentB;
uniform vec4 _FmWentC;
uniform vec4 _FmWentD;
uniform vec4 _FmClouds;      // x: 1 if this frame's clouds are given; y: how much of what is behind them they must hide to be followed instead of it
uniform sampler2D _FmFar;          // the far camera's depths of its solid things, as it drew them this frame
uniform sampler2D _FmCloudsPic;    // the clouds, as laid on the picture: a, how much shows through them
uniform sampler2D _FmCloudsDist;   // r: how far off along the ray they are, on the whole, km
uniform sampler2D _CameraDepthTexture;
in vec2 vs_TEXCOORD0;
out vec4 SV_Target0;

void main()
{
    vec2 uv = vs_TEXCOORD0;
    // (the way this pixel looks, as long as one metre along the camera's axis: a place one metre ahead is at (x + [0][2]) / [0][0]
    // across, where x runs from -1 to 1 over the picture)
    vec2 c = (uv * 2.0 - 1.0 + _FmLook.zw) / _FmLook.xy;
    vec3 way = _FmAhead.xyz + _FmRight.xyz * c.x + _FmUp.xyz * c.y;
    float along = length(way);
    bool backwards = _FmNearZ.w > 0.5;
    float d = textureLod(_CameraDepthTexture, uv, 0.0).r;
    bool own = backwards ? d > 0.0 : d < 1.0;
    // (how far off along the ray the solid thing here is: nothing found, as good as endless)
    float t = 1e30;
    if (own) t = along / (_FmNearZ.x * d + _FmNearZ.y);
    else if (_FmNearZ.z > 0.5)
    {
        float f = textureLod(_FmFar, uv, 0.0).r;
        if (backwards ? f > 0.0 : f < 1.0) t = along / (_FmFarZ.x * f + _FmFarZ.y);
    }
    // The sea, where its level is nearer: from above, where the ray first meets the sphere; from under the water, where it leaves it.
    // (The camera's height above it, h, is handed over worked out in double precision: |middle|^2 - R^2 is h (2R + h), and the
    // nearer meeting is that over b + the root, which loses nothing where the ray only grazes the sea, far off.)
    bool sea = false;
    if (_FmSea.w > 0.0)
    {
        vec3 n = way / along;
        float b = dot(n, _FmSea.xyz), h = _FmSeaAt.x, q = h * (2.0 * _FmSea.w + h);
        float disc = b * b - q;
        if (disc >= 0.0)
        {
            float root = sqrt(disc);
            float meets = h >= 0.0 ? (b > 0.0 ? q / (b + root) : -1.0) : b + root;
            if (meets > 0.0 && meets < t) { t = meets; sea = true; }
        }
    }
    // The near camera's own solid thing in front of the sea: the game's motion for it stands, the craft's own among them. But the game
    // writes the motion of what moves only so far out: 332 m on Direct3D (1581 times the camera's nearest, whatever the thing: found
    // 2026-12-24, by reading the picture at a rocket that flew past a held camera; most likely it draws them a shade farther off than they
    // are, and past that they lie behind the farthest it can tell). Past that a rocket was taken for a thing that stands, its past was
    // fetched from the cloud or the sky behind it, and the smoothing left a lattice of dots of it. So there a craft goes as it goes, and
    // all else with the planet.
    if (own && !sea && _FmSeaAt.y < 0.5 && (_FmSeaAt.z <= 0.0 || t < _FmSeaAt.z * along)) discard;
    bool thing = t < 1e29 && !sea;
    for (int once = _FmClouds.x > 0.5 ? 0 : 1; once < 1; once++)
    {
        float hides = 1.0 - textureLod(_FmCloudsPic, uv, 0.0).a;
        float at = textureLod(_FmCloudsDist, uv, 0.0).r * 1000.0;
        if (hides > _FmClouds.y && at > 0.0 && at < t) { t = at; thing = false; }
    }
    vec4 here = t < 1e29 ? vec4(way * (t / along), 1.0) : vec4(way, 0.0);
    vec4 was = t < 1e29 ? vec4(dot(_FmGoesX, here), dot(_FmGoesY, here), dot(_FmGoesZ, here), 1.0) : here;
    if (thing)
    {
        vec3 a = here.xyz - _FmCraftA.xyz, b = here.xyz - _FmCraftB.xyz, c_ = here.xyz - _FmCraftC.xyz, d_ = here.xyz - _FmCraftD.xyz;
        if (dot(a, a) < _FmCraftA.w * _FmCraftA.w) was = vec4(here.xyz - _FmWentA.xyz, 1.0);
        else if (dot(b, b) < _FmCraftB.w * _FmCraftB.w) was = vec4(here.xyz - _FmWentB.xyz, 1.0);
        else if (dot(c_, c_) < _FmCraftC.w * _FmCraftC.w) was = vec4(here.xyz - _FmWentC.xyz, 1.0);
        else if (dot(d_, d_) < _FmCraftD.w * _FmCraftD.w) was = vec4(here.xyz - _FmWentD.xyz, 1.0);
    }
    vec2 now = vec2(dot(_FmNowX, here), dot(_FmNowY, here)) / max(dot(_FmNowW, here), 1e-6);
    vec2 before = vec2(dot(_FmWasX, was), dot(_FmWasY, was)) / max(dot(_FmWasW, was), 1e-6);
    // (in widths and heights of the picture: half of what the two differ by, which runs from -1 to 1)
    vec2 moved = clamp((now - before) * 0.5, vec2(-1.0), vec2(1.0));
    SV_Target0 = vec4(moved, 0.0, 1.0);
}
#endif
