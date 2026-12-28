using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

namespace Keystone
{
    /// <summary>
    /// A world's air, for every mod that draws something far off in it (Natural Weather's clouds, Natural Ocean's sea; until
    /// 2026-12-24 Natural Weather's own): how much sunlight comes through it to any height with the sun at any angle (a
    /// small table the shader reads: a low sun comes through red, and a cloud top still in sunlight after the ground has gone
    /// dark is lit pink, then not at all once the planet itself is in the way), how thick it is with height, and the colour of
    /// its sky.
    ///
    /// Worked out from the game's own air for that world (its pressure and temperature with height, which give how dense it is)
    /// and the three wavelengths the game draws its sky with (air scatters short waves more, by the fourth power), with Earth's
    /// air for the scale: blue is lost 4 times faster than red. Once for each world, on another thread.
    ///
    /// Where Scatterer draws the world's air (its config for that world, as the game has read it: Scatterer itself is only read,
    /// never touched), the clouds' air is Scatterer's: its scattering and the heights it falls off over, the haze's in the lowest
    /// kilometre or so. Until 2026-10-18 the clouds had their own, much clearer air (on Kerbin Earth's scattering over 5.6 km and
    /// a haze of 2.2 per million metres, against Scatterer's 2.6 times the scattering over 3.84 km and 12 of haze over 1 km): a
    /// cloud 50 km off kept 26 % of its blue and 73 % of its red light where the ground behind it kept 4.5 and 51, so far clouds
    /// stood out clearer than the land at their distance, which the eye reads as nearer and so smaller (the owner, 2026-10-17:
    /// "the clouds ... are way too tiny ... the atmosphere feels way too small"; research/rendering/notes/cloud-scale.md).
    /// </summary>
    public sealed class WorldAir
    {
        public const int Across = 128, Up = 48;
        /// <summary>How strong the game shows the light of its air: Scatterer's sun (100) for each part of its exposure, with a white
        /// thing facing the sun as 1. With the haze's own light at 0.53 of what the sums give (in the shaders) and the light scattered again at
        /// ManyShown, clouds and land end in the same haze to 6 parts of 255, with the sun 75, 35, 12 and 5 degrees up, before
        /// the camera and behind it (hazepair.py and hazefit4.py, over a land painted black, 2026-12-24).</summary>
        public const float SunShown = 31.83f, ManyShown = 0.87f;

        public Texture2D Lut;
        /// <summary>The table the shaders read (_AirTable): the same sunlight below, finer near the ground and near the horizon,
        /// and over it the light the air holds that has been scattered more than once.</summary>
        public Texture2D Both;
        public float Top;               // the top of the air (m above the radius)
        public float ScaleHeight;       // how far up the air keeps a mean thickness (m)
        public Vector3 Rayleigh;        // how much a metre of air at the bottom scatters, red green blue
        public float Haze;              // and the same for haze (all colours alike)
        public float RayleighHeight;    // how far up the air's own scattering falls by e (m)
        public float HazeHeight;        // and the haze's
        public bool Scatterers;         // (taken from Scatterer's config for the world)
        public float HazeAhead = 0.8f;  // how far the haze throws its light on ahead (the phase function's g)
        public float Shown = 0.15f * SunShown;      // how bright the game shows the air's light (white facing the sun is 1)
        public float Coloured = 1f;     // how much of its colour the air's thinning of light keeps as the game shows it (0: all colours dimmed alike)
        Vector3 ozone; float ozoneHeight, ozoneWide = 1f, reflects = 0.1f;
        public Color Sky;               // the sky's colour as light (its brightest part 1)
        public Color SkyOwn;            // (the same before it is taken a quarter of the way to white: the air's own scattering's colour)
        public bool Ready => Lut != null;

        Color[] made, madeBoth;
        Task working;

        static readonly Dictionary<string, WorldAir> known = new Dictionary<string, WorldAir>();

        public static WorldAir Of(CelestialBody body)
        {
            if (known.TryGetValue(body.bodyName, out WorldAir air))
            {
                air.Finish();
                return air;
            }
            air = new WorldAir();
            known[body.bodyName] = air;
            air.Begin(body);
            return air;
        }

        void Begin(CelestialBody body)
        {
            double R = body.Radius;
            Top = (float)Math.Max(1000.0, body.atmosphereDepth);
            // How dense the air is with height, from the game's own figures (as a share of its density at the bottom).
            const int N = 512;
            var dense = new double[N + 1];
            double bottom = 0.0;
            for (int i = 0; i <= N; i++)
            {
                double h = Top * i / (double)N;
                double d = 0.0;
                try { d = body.GetDensity(body.GetPressure(h), body.GetTemperature(h)); } catch (Exception) { }
                if (double.IsNaN(d) || d < 0.0) d = 0.0;
                if (i == 0) bottom = d;
                dense[i] = d;
            }
            if (bottom <= 0.0) { for (int i = 0; i <= N; i++) dense[i] = Math.Exp(-Top * i / (double)N / 5600.0); bottom = 1.0; }
            double column = 0.0;
            for (int i = 0; i <= N; i++) { dense[i] /= bottom; column += dense[i] * Top / N; }
            ScaleHeight = (float)Math.Max(200.0, column);
            // Scattering at the bottom: Earth's air (5.8, 13.5, 33.1 per million metres at 680, 550, 440 nm) moved to the game's
            // wavelengths for this world's sky, and scaled by how dense this air is against Earth's.
            Color w = new Color(0.65f, 0.57f, 0.475f);
            try { if (body.afg != null && body.afg.waveLength.r > 0.1f && body.afg.waveLength.g > 0.1f && body.afg.waveLength.b > 0.1f) w = body.afg.waveLength; } catch (Exception) { }
            double thick = Math.Max(0.02, Math.Min(10.0, bottom / 1.225));
            Func<double, double> scatter = l => 33.1e-6 * Math.Pow(0.44 / l, 4.0) * thick;
            Rayleigh = new Vector3((float)scatter(w.r), (float)scatter(w.g), (float)scatter(w.b));
            Haze = (float)(2.2e-6 * thick);
            RayleighHeight = HazeHeight = ScaleHeight;
            if (FromScatterer(body.bodyName, out Vector3 sRay, out float sRayH, out float sHaze, out float sHazeH))
            {
                Rayleigh = sRay; RayleighHeight = sRayH; Haze = sHaze; HazeHeight = sHazeH; Scatterers = true;
                MoreOfScatterer(body.bodyName);
            }
            var s = new Vector3(1f / Mathf.Pow(w.r, 4f), 1f / Mathf.Pow(w.g, 4f), 1f / Mathf.Pow(w.b, 4f));
            float most = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
            SkyOwn = new Color(s.x / most, s.y / most, s.z / most);
            Sky = Color.Lerp(SkyOwn, Color.white, 0.25f);

            Vector3 ray = Rayleigh;
            float haze = Haze, top = Top, rayH = Scatterers ? RayleighHeight : 0f, hazeH = Scatterers ? HazeHeight : 0f;
            working = Task.Run(() => { made = Table(R, top, dense, ray, haze, rayH, hazeH); madeBoth = TableBoth(R); });
        }

        /// <summary>Scatterer's air for a world, from its config as the game read it (Scatterer_atmosphere, Atmo, by name): its
        /// lengths are in kilometres. False where there is none, or it cannot be read.</summary>
        static bool FromScatterer(string name, out Vector3 ray, out float rayH, out float haze, out float hazeH)
        {
            ray = Vector3.zero; rayH = haze = hazeH = 0f;
            try
            {
                foreach (ConfigNode top in GameDatabase.Instance.GetConfigNodes("Scatterer_atmosphere"))
                    foreach (ConfigNode atmo in top.GetNodes("Atmo"))
                    {
                        if (atmo.GetValue("name") != name) continue;
                        string br = atmo.GetValue("m_betaR"), hr = atmo.GetValue("HR"), bm = atmo.GetValue("BETA_MSca"), hm = atmo.GetValue("HM");
                        if (br == null || hr == null || bm == null || hm == null) return false;
                        Vector3 b = ConfigNode.ParseVector3(br), m = ConfigNode.ParseVector3(bm);
                        float h1 = float.Parse(hr, CultureInfo.InvariantCulture), h2 = float.Parse(hm, CultureInfo.InvariantCulture);
                        if (!(h1 > 0f) || !(h2 > 0f) || !(b.z > 0f)) return false;
                        ray = b * 1e-3f; rayH = h1 * 1000f; haze = (m.x + m.y + m.z) / 3f * 1e-3f; hazeH = h2 * 1000f;
                        return true;
                    }
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>The rest of what Scatterer's config says of a world's air: how far its haze throws light ahead, its ozone, what
        /// its ground gives back, and how bright it is shown (each left as it is where the config does not say).</summary>
        void MoreOfScatterer(string name)
        {
            try
            {
                foreach (ConfigNode top in GameDatabase.Instance.GetConfigNodes("Scatterer_atmosphere"))
                    foreach (ConfigNode atmo in top.GetNodes("Atmo"))
                    {
                        if (atmo.GetValue("name") != name) continue;
                        float Is(ConfigNode n, string key, float usual) => n != null && float.TryParse(n.GetValue(key), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : usual;
                        HazeAhead = Mathf.Clamp(Is(atmo, "m_mieG", HazeAhead), 0f, 0.95f);
                        reflects = Mathf.Clamp01(Is(atmo, "averageGroundReflectance", reflects));
                        string oz = atmo.GetValue("ozoneAbsorption");
                        if (oz != null && atmo.GetValue("useOzone") != "False")
                        {
                            ozone = ConfigNode.ParseVector3(oz) * 1e-3f; ozoneHeight = Is(atmo, "ozoneHeight", 20f) * 1000f; ozoneWide = Mathf.Max(Is(atmo, "ozoneFalloff", 12f) * 1000f, 1f);
                        }
                        ConfigNode points = atmo.GetNode("configPoints"), low = points != null && points.nodes.Count > 0 ? points.nodes[0] : null;
                        Shown = Mathf.Max(Is(low, "scatteringExposure", 0.2f), 0f) * SunShown;
                        Coloured = Mathf.Clamp01(Is(low, "extinctionTint", 1f));
                        return;
                    }
            }
            catch (Exception) { }
        }

        /// <summary>The grown skies' table (skies.glsl's sunThroughAir and manyInAir): across, the sine q |q| of the sun's height (q -1
        /// to 1); up, the height (its share of the top, squared), twice: first the sunlight that comes through to there, then the
        /// light that has been scattered twice and more, the same from all sides (a white thing facing the sun over the air is 1).
        /// The second is the whole sum, scattering after scattering, worked out on a coarser net: along 24 ways from each of 40
        /// heights, the air alike to all sides. 12 times round leaves under a hundredth out.</summary>
        Color[] TableBoth(double R)
        {
            double top = Top, rt = R + top, hr = Math.Max(RayleighHeight, 1f), hm = Math.Max(HazeHeight, 1f);
            double[] ray = { Rayleigh.x, Rayleigh.y, Rayleigh.z }, oz = { ozone.x, ozone.y, ozone.z };
            const double taken = 1.0 / 0.9;            // (haze takes a little more light than it scatters: Scatterer's)
            double haze = Haze, g = HazeAhead;
            void Dense(double h, out double a, out double b, out double c)
            {
                h = Math.Max(h, 0.0); a = Math.Exp(-h / hr); b = Math.Exp(-h / hm); c = Math.Max(0.0, 1.0 - Math.Abs(h - ozoneHeight) / ozoneWide);
            }
            void Sun(double h, double mu, double[] o)
            {
                double r = R + h, disc = r * r * (mu * mu - 1.0) + R * R;
                o[0] = o[1] = o[2] = 0.0;
                if (mu < 0.0 && disc >= 0.0) return;
                double far = -r * mu + Math.Sqrt(Math.Max(0.0, r * r * (mu * mu - 1.0) + rt * rt)), ca = 0.0, cb = 0.0, cc = 0.0;
                const int S = 40;
                for (int k = 0; k < S; k++)
                {
                    double q0 = k / (double)S, q1 = (k + 1.0) / S, s = far * (k + 0.5) * (k + 0.5) / (S * (double)S), ds = far * (q1 * q1 - q0 * q0);
                    Dense(Math.Sqrt(r * r + s * s + 2.0 * r * mu * s) - R, out double a, out double b, out double c);
                    ca += a * ds; cb += b * ds; cc += c * ds;
                }
                for (int k = 0; k < 3; k++) o[k] = Math.Exp(-ca * ray[k] - cb * haze * taken - cc * oz[k]);
            }
            const int Nh = 40, Nm = 40, Ways = 24, Steps = 32;
            const double Low = -0.25;
            var hs = new double[Nh]; var ms = new double[Nm];
            for (int i = 0; i < Nh; i++) hs[i] = top * Math.Pow(i / (Nh - 1.0), 2.2);
            for (int j = 0; j < Nm; j++) ms[j] = Low + (1.0 - Low) * j / (Nm - 1.0);
            double At(double h) => Math.Min(Nh - 1.0001, Math.Pow(Math.Max(0.0, Math.Min(1.0, h / top)), 1.0 / 2.2) * (Nh - 1.0));
            var E = new double[Nh, Nm, 3]; var sun = new double[3];
            for (int i = 0; i < Nh; i++) for (int j = 0; j < Nm; j++) { Sun(hs[i], ms[j], sun); for (int c = 0; c < 3; c++) E[i, j, c] = sun[c] * Math.PI; }
            // (the ways: evenly by their sine, up and down apart, so that none lies along the horizon)
            var phase = new double[Ways, Nm, 2];
            var way = new double[Ways];
            for (int k = 0; k < Ways; k++)
            {
                double x = (k + 0.5) / Ways * 2.0 - 1.0; way[k] = x;
                for (int j = 0; j < Nm; j++)
                {
                    double pa = 0.0, pb = 0.0;
                    for (int q = 0; q < 24; q++)
                    {
                        double c = x * ms[j] + Math.Sqrt(Math.Max(0.0, (1.0 - x * x) * (1.0 - ms[j] * ms[j]))) * Math.Cos((q + 0.5) / 24.0 * Math.PI);
                        pa += 3.0 / (16.0 * Math.PI) * (1.0 + c * c);
                        pb += 1.5 / (4.0 * Math.PI) * (1.0 - g * g) * Math.Pow(1.0 + g * g - 2.0 * g * c, -1.5) * (1.0 + c * c) / (2.0 + g * g);
                    }
                    phase[k, j, 0] = pa / 24.0; phase[k, j, 1] = pb / 24.0;
                }
            }
            // what each step of each way holds: where in height, and how much of its scattered light reaches the way's foot
            var at = new double[Nh, Ways, Steps]; var part = new double[Nh, Ways, Steps, 3]; var partHaze = new double[Nh, Ways, Steps, 3]; var ground = new double[Nh, Ways, 3];
            for (int i = 0; i < Nh; i++)
                for (int k = 0; k < Ways; k++)
                {
                    double r = R + hs[i], x = way[k], disc = r * r * (x * x - 1.0) + R * R; bool hits = x < 0.0 && disc >= 0.0;
                    double far = hits ? -r * x - Math.Sqrt(disc) : -r * x + Math.Sqrt(Math.Max(0.0, r * r * (x * x - 1.0) + rt * rt));
                    double t0 = 0.0, t1 = 0.0, t2 = 0.0;
                    for (int s = 0; s < Steps; s++)
                    {
                        double q0 = s / (double)Steps, q1 = (s + 1.0) / Steps, d = far * (s + 0.5) * (s + 0.5) / (Steps * (double)Steps), ds = far * (q1 * q1 - q0 * q0), h = Math.Sqrt(r * r + d * d + 2.0 * r * x * d) - R;
                        Dense(h, out double a, out double b, out double c);
                        at[i, k, s] = At(h);
                        double e0 = (a * ray[0] + b * haze * taken + c * oz[0]) * ds, e1 = (a * ray[1] + b * haze * taken + c * oz[1]) * ds, e2 = (a * ray[2] + b * haze * taken + c * oz[2]) * ds;
                        double w0 = Math.Exp(-t0 - e0 * 0.5) * ds, w1 = Math.Exp(-t1 - e1 * 0.5) * ds, w2 = Math.Exp(-t2 - e2 * 0.5) * ds;
                        part[i, k, s, 0] = w0 * a * ray[0]; part[i, k, s, 1] = w1 * a * ray[1]; part[i, k, s, 2] = w2 * a * ray[2];
                        partHaze[i, k, s, 0] = w0 * b * haze; partHaze[i, k, s, 1] = w1 * b * haze; partHaze[i, k, s, 2] = w2 * b * haze;
                        t0 += e0; t1 += e1; t2 += e2;
                    }
                    if (hits) { ground[i, k, 0] = Math.Exp(-t0); ground[i, k, 1] = Math.Exp(-t1); ground[i, k, 2] = Math.Exp(-t2); }
                }
            var all = new double[Nh, Nm, 3]; double[,,] from = null; var down = new double[Nm, 3];
            for (int j = 0; j < Nm; j++) for (int c = 0; c < 3; c++) down[j, c] = E[0, j, c] * Math.Max(0.0, ms[j]);
            for (int turn = 0; turn < 12; turn++)
            {
                var next = new double[Nh, Nm, 3]; var floor = new double[Nm, 3];
                for (int i = 0; i < Nh; i++)
                    for (int k = 0; k < Ways; k++)
                    {
                        for (int s = 0; s < Steps; s++)
                        {
                            double f = at[i, k, s]; int a = (int)f; f -= a;
                            for (int j = 0; j < Nm; j++)
                                for (int c = 0; c < 3; c++)
                                {
                                    double L = from == null
                                        ? (E[a, j, c] * (1.0 - f) + E[a + 1, j, c] * f) * (part[i, k, s, c] * phase[k, j, 0] + partHaze[i, k, s, c] * phase[k, j, 1])
                                        : (from[a, j, c] * (1.0 - f) + from[a + 1, j, c] * f) * (part[i, k, s, c] + partHaze[i, k, s, c]);
                                    next[i, j, c] += L / Ways;
                                    if (i == 0 && way[k] > 0.0) floor[j, c] += L * way[k] * 4.0 * Math.PI / Ways;
                                }
                        }
                        if (ground[i, k, 0] + ground[i, k, 1] + ground[i, k, 2] > 0.0)
                            for (int j = 0; j < Nm; j++) for (int c = 0; c < 3; c++) next[i, j, c] += ground[i, k, c] * down[j, c] * reflects / Math.PI / Ways;
                    }
                for (int i = 0; i < Nh; i++) for (int j = 0; j < Nm; j++) for (int c = 0; c < 3; c++) all[i, j, c] += next[i, j, c];
                from = next; down = floor;
            }
            var o2 = new Color[Across * Up * 2];
            for (int v = 0; v < Up; v++)
            {
                double h = top * (v / (Up - 1.0)) * (v / (Up - 1.0));
                for (int u = 0; u < Across; u++)
                {
                    double q = u / (Across - 1.0) * 2.0 - 1.0, mu = q * Math.Abs(q);
                    Sun(h, mu, sun); o2[u + v * Across] = new Color((float)sun[0], (float)sun[1], (float)sun[2], 1f);
                    double f = At(h), m = Math.Max(0.0, Math.Min(Nm - 1.0001, (mu - Low) / (1.0 - Low) * (Nm - 1.0))); int a = (int)f, b = (int)m; f -= a; m -= b;
                    double Get(int c) => (all[a, b, c] * (1.0 - m) + all[a, b + 1, c] * m) * (1.0 - f) + (all[a + 1, b, c] * (1.0 - m) + all[a + 1, b + 1, c] * m) * f;
                    o2[u + (v + Up) * Across] = new Color((float)Get(0) * ManyShown, (float)Get(1) * ManyShown, (float)Get(2) * ManyShown, 1f);
                }
            }
            return o2;
        }

        /// <summary>The table: across, the sine of the sun's height (-1 to 1); up, the height (0 to the top of the air). With rayH
        /// and hazeH (m, Scatterer's), each thins with height by its own; without (0), both as the game's air does.</summary>
        static Color[] Table(double R, double top, double[] dense, Vector3 ray, float haze, float rayH, float hazeH)
        {
            var o = new Color[Across * Up];
            double Rt = R + top;
            int N = dense.Length - 1;
            for (int j = 0; j < Up; j++)
            {
                double h = top * j / (Up - 1.0);
                double r0 = R + h;
                for (int i = 0; i < Across; i++)
                {
                    double mu = i / (Across - 1.0) * 2.0 - 1.0;
                    // (the planet itself in the way: no sunlight at all)
                    double disc = r0 * r0 * (mu * mu - 1.0) + R * R;
                    if (mu < 0.0 && disc >= 0.0) { o[i + j * Across] = new Color(0f, 0f, 0f, 1f); continue; }
                    double toTop = -r0 * mu + Math.Sqrt(Math.Max(0.0, r0 * r0 * (mu * mu - 1.0) + Rt * Rt));
                    const int S = 40;
                    double ds = toTop / S, column = 0.0, columnH = 0.0;
                    for (int k = 0; k < S; k++)
                    {
                        double s = (k + 0.5) * ds;
                        double r = Math.Sqrt(r0 * r0 + s * s + 2.0 * r0 * mu * s);
                        if (rayH > 0f)
                        {
                            if (r - R >= top) continue;
                            column += Math.Exp(-Math.Max(0.0, r - R) / rayH) * ds;
                            columnH += Math.Exp(-Math.Max(0.0, r - R) / hazeH) * ds;
                            continue;
                        }
                        double at = (r - R) / top * N;
                        if (at >= N) continue;
                        if (at < 0.0) at = 0.0;
                        int a = (int)at;
                        double f = at - a;
                        column += (dense[a] * (1.0 - f) + dense[Math.Min(N, a + 1)] * f) * ds;
                    }
                    if (rayH <= 0f) columnH = column;
                    o[i + j * Across] = new Color((float)Math.Exp(-column * ray.x - columnH * haze), (float)Math.Exp(-column * ray.y - columnH * haze), (float)Math.Exp(-column * ray.z - columnH * haze), 1f);
                }
            }
            return o;
        }

        void Finish()
        {
            if (Lut != null || working == null || !working.IsCompleted || made == null) return;
            Lut = new Texture2D(Across, Up, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Weather: sunlight through the air" };
            Lut.SetPixels(made);
            Lut.Apply(false, false);           // (kept readable: Through reads it back)
            made = null;
            if (madeBoth == null) return;
            Both = new Texture2D(Across, Up * 2, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Weather: the air's light" };
            Both.SetPixels(madeBoth);
            Both.Apply(false, true);
            madeBoth = null;
        }

        static readonly int idTable = Shader.PropertyToID("_AirTable"), idScatter = Shader.PropertyToID("_AirScatter"), idHigh = Shader.PropertyToID("_AirHigh"), idShown = Shader.PropertyToID("_AirShown");

        /// <summary>
        /// The air handed to a shader that lays the game's own haze on what it draws: _AirTable (Both), _AirScatter (what a metre at
        /// the bottom scatters, red green blue, and of haze), _AirHigh (over what heights the two thin out by e, m; the top of the air;
        /// the world's radius), _AirShown (how far the haze throws light ahead; how bright the game shows its air; how much of its
        /// colour the thinning keeps; and last a number of the caller's own). False until it is worked out.
        ///
        /// How it is used: along the line from the eye, at some six places, the sunlight there (the table's lower half) times what is
        /// scattered this way, and the light scattered already (its upper half) times all that is scattered; summed, times the sun's
        /// colour and 3 _AirShown.y, x. What is seen through it is taken back through the film's curve the game shows its air by
        /// (Scatterer's: x (10.64 x + 1) / (8.67 x^2 + 22.82 x + 2.738)), thinned by the air, x added, and shown by the curve again.
        /// skies.glsl (throughAir) and ocean.glsl (airAlong) hold it.
        /// </summary>
        public bool Hand(Material m, double radius, float own)
        {
            if (Both == null) return false;
            m.SetTexture(idTable, Both);
            m.SetVector(idScatter, new Vector4(Rayleigh.x, Rayleigh.y, Rayleigh.z, Haze));
            m.SetVector(idHigh, new Vector4(RayleighHeight, HazeHeight, Top, (float)radius));
            m.SetVector(idShown, new Vector4(HazeAhead, Shown, Coloured, own));
            return true;
        }

        /// <summary>The sunlight that comes through the air to a height with the sun at a height (its sine), worked out on the processor from the table (for the light the clouds are given from round about).</summary>
        public Color Through(float height, float sunUp)
        {
            if (Lut == null) return Color.white;
            float u = Mathf.Clamp01(sunUp * 0.5f + 0.5f), v = Mathf.Clamp01(height / Mathf.Max(Top, 1f));
            return Lut.GetPixelBilinear(u, v);
        }
    }
}
