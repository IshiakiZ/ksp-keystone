using System;
using System.Collections.Generic;
using UnityEngine;

namespace Keystone
{
    /// <summary>What kind of cloud a layer is.</summary>
    public enum CloudKind
    {
        None = 0,
        Cumulus,          // heaped fair-weather cloud, flat-bottomed, in separate heads
        Cumulonimbus,     // the thunderstorm cloud, from low down to an anvil at the top
        Stratocumulus,    // a low lumpy sheet, often with gaps
        Stratus,          // a low grey sheet with no shape
        Nimbostratus,     // a thick dark sheet that rains or snows steadily
        Altocumulus,      // middle-level, in rolls or patches
        Altostratus,      // a middle-level grey veil the sun shows through as through ground glass
        Cirrus,           // high, thin, made of ice, in wisps
        Fog,              // cloud lying on the ground
        Dust,             // dust raised by the wind (Duna's storms)
    }

    /// <summary>How a fog came about, which says where it lies, how deep it is and when it goes (since Keystone 0.8).</summary>
    public enum FogKind
    {
        None,
        Radiation,        // ground fog: a still, clear night over land; shallow; gone by the middle of the morning
        Advection,        // sea fog: damp air over cooler sea, in banks that drift, onto the coast by night; deep
        Upslope,          // hill fog: damp air lifted over high ground, cloud lying on the hills
        Steam,            // cold air over open water at the end of the night: wisps a few metres high
        Frontal,          // under the steady rain of a wet system, in cool air: rain and fog together
    }

    /// <summary>One layer of cloud over a place.</summary>
    public struct CloudLayer
    {
        public CloudKind Kind;
        /// <summary>How much of the sky it covers, 0 to 1, taken over a few kilometres round.</summary>
        public float Cover;
        /// <summary>Its base and its top, in metres above sea level.</summary>
        public float Base, Top;
        /// <summary>How much water it holds, 0 to 1: nothing a thin white cloud, 1 a dark one heavy with rain.</summary>
        public float Water;
    }

    /// <summary>The weather at one place and moment.</summary>
    public struct WeatherHere
    {
        /// <summary>The low clouds (up to about 2 km above the ground: cumulus, stratus, the base of a storm), the middle ones and the high ones.</summary>
        public CloudLayer Low, Middle, High;
        /// <summary>What falls at the ground, 0 to 1: 0.1 drizzle, 0.3 steady rain, 0.6 heavy, 1 a cloudburst (about 50 mm an hour).</summary>
        public float Rain;
        /// <summary>The share of it that falls as snow, 0 to 1.</summary>
        public float Snow;
        /// <summary>
        /// The share of it that is rain falling into air below freezing and freezing where it lands (glaze: freezing rain),
        /// and the share that has frozen again on the way down and lands as ice pellets, each 0 to 1. With Snow they come
        /// to no more than 1; what is left of 1 is plain rain. (Since Keystone 0.8; nothing from a weather mod that does
        /// not know of them.)
        /// </summary>
        public float Freezing, Pellets;
        /// <summary>Hail falling here now, 0 to 1 (how thickly), and the size of its stones across, millimetres. Apart from Rain: hail falls with rain or without (since Keystone 0.8).</summary>
        public float Hail, HailSize;
        /// <summary>How stormy, 0 to 1: thunderstorms within about twenty kilometres, and how strong.</summary>
        public float Storm;
        /// <summary>Fog at the ground, 0 to 1.</summary>
        public float Fog;
        /// <summary>
        /// What kind of fog; how deep it lies over the ground, metres (over the ground as it really is where one stands:
        /// a weather mod's own map of the ground is coarse; nothing: not known, take the low layer's top); and whether
        /// its droplets are colder than ice and freeze on what they touch (freezing fog: rime). (Since Keystone 0.8;
        /// nothing from a weather mod that does not know of them.)
        /// </summary>
        public FogKind FogOf;
        public float FogDeep;
        public bool FogFreezes;
        /// <summary>Dust in the air, 0 to 1 (Duna's storms).</summary>
        public float Dust;
        /// <summary>How far one can see along the ground, in metres.</summary>
        public float Seeing;
        /// <summary>The wind ten metres above the ground: east, north, up, in metres a second, without the gusts.</summary>
        public Vector3d Wind;
        /// <summary>How gusty: the typical size of a gust there (one standard deviation), metres a second.</summary>
        public float Gusts;
        /// <summary>How the low clouds move over the place: east, north, up, metres a second.</summary>
        public Vector3d Drift;
        /// <summary>The temperature at the ground, kelvin, as the game has it (0 where no weather mod answers).</summary>
        public float Temperature;

        /// <summary>How much of the sky is covered by all the layers together, 0 to 1.</summary>
        public float Cover => 1f - (1f - Low.Cover) * (1f - Middle.Cover) * (1f - High.Cover);
    }

    /// <summary>A storm, or a shower: a cell of heaped cloud that grows, rains and dies within an hour or so.</summary>
    public struct WeatherCell
    {
        /// <summary>The same number for the same cell all its life.</summary>
        public int Id;
        /// <summary>Its middle, in degrees.</summary>
        public double Latitude, Longitude;
        /// <summary>How far its rain reaches from the middle, metres.</summary>
        public float Radius;
        /// <summary>Its base and its top (the anvil's), metres above sea level.</summary>
        public float Base, Top;
        /// <summary>How far through its life it is, 0 to 1 (strongest from about 0.3 to 0.7).</summary>
        public float Life;
        /// <summary>How strong it is now, 0 to 1.</summary>
        public float Strength;
        /// <summary>How hard it rains in its middle now, 0 to 1.</summary>
        public float Rain;
        /// <summary>A thunderstorm (it makes lightning), or a shower (it does not).</summary>
        public bool Thunder;
        /// <summary>How it moves: east, north, up, metres a second.</summary>
        public Vector3d Drift;
        /// <summary>The way its rain falls and its anvil trails (a unit: east, north), where that is not the wind aloft's: one of a squall line's row leans back over the ground it has crossed (nought for all others).</summary>
        public Vector3d Leans;
    }

    /// <summary>A flash of lightning.</summary>
    public struct WeatherFlash
    {
        public int Id;
        public CelestialBody Body;
        /// <summary>Where its channel is, in degrees (for a flash to the ground, where it strikes).</summary>
        public double Latitude, Longitude;
        /// <summary>The bottom and top of the channel, metres above sea level.</summary>
        public float Bottom, Top;
        /// <summary>To the ground; otherwise within or between the clouds.</summary>
        public bool Ground;
        /// <summary>When it begins (the game's universal time, seconds).</summary>
        public double Time;
        /// <summary>How bright, 1 an ordinary flash.</summary>
        public float Brightness;
        /// <summary>How many strokes down the same channel (each one a flicker), 1 to 6.</summary>
        public int Strokes;
        /// <summary>For its shape: the same seed makes the same crooked channel.</summary>
        public int Seed;
    }

    /// <summary>How the clouds change the light at a place, for whatever lights the scene.</summary>
    public struct WeatherShade
    {
        /// <summary>How much of the sun's direct light gets through the clouds between the place and the sun, 0 to 1.</summary>
        public float Sun;
        /// <summary>The sky's light against a clear sky's: 1 clear; more under a bright, thin overcast (the sunlight spread out over the whole sky); less under a dark one.</summary>
        public float Sky;
        /// <summary>How far the sky's light has lost its own colour to the grey-white of cloud, 0 to 1.</summary>
        public float Grey;
        /// <summary>
        /// Whether the weather mod dims the sun itself just now (where it draws clouds of its own, they dim the sun's strength by
        /// the cloud really in the way as they are drawn): then a mod that lights the scene must not dim the sun again, but should
        /// still count Sun for the light the clouds spread over the sky and for how much an eye or a camera opens for it.
        /// </summary>
        public bool SunDimmed;

        public static readonly WeatherShade Clear = new WeatherShade { Sun = 1f, Sky = 1f, Grey = 0f };
    }

    /// <summary>
    /// What a weather mod answers. One at a time: the first to set itself as Weather.Provider. At, Cloud and Cells may be
    /// called from any thread (so a mod can fill a picture of the weather on a thread of its own: Cloud costs about a
    /// tenth of a millisecond); Wind and Shade take positions in world space, which move with the game's floating origin,
    /// so ask them on the game's thread (elsewhere they answer as for a still, clear day).
    /// </summary>
    public interface IWeather
    {
        /// <summary>The mod's name, for what readouts say.</summary>
        string Name { get; }
        /// <summary>The weather at a place (degrees) and time.</summary>
        WeatherHere At(CelestialBody body, double latitude, double longitude, double ut);
        /// <summary>The wind at a point in the game's world space, gusts and all: a vector in world space, metres a second.</summary>
        Vector3d Wind(CelestialBody body, Vector3d world, double ut);
        /// <summary>How much cloud there is at a point (degrees, metres above sea level), 0 to 1: the pattern the clouds are drawn from, heads of cumulus, gaps in a sheet, down to about a kilometre.</summary>
        float Cloud(CelestialBody body, double latitude, double longitude, double altitude, double ut);
        /// <summary>The storms and showers within a distance (metres) of a place, added to the list; gives back how many.</summary>
        int Cells(CelestialBody body, double latitude, double longitude, double radius, double ut, List<WeatherCell> into);
        /// <summary>How the clouds change the light at a point in world space, for a sun in the given direction (from the point, world space).</summary>
        WeatherShade Shade(CelestialBody body, Vector3d world, Vector3d toSun, double ut);
    }

    /// <summary>
    /// The weather, as every mod sees it (since Keystone 0.7). A weather mod sets itself as the Provider; anything that
    /// draws clouds, lights the scene, flies a craft or blows smoke asks here, and so all of them agree. Without a
    /// weather mod the answers are those of a still, clear day, and nothing needs to check.
    ///
    /// Coordinates: latitude and longitude in degrees as the game gives them, heights in metres above sea level, times
    /// in the game's universal time (seconds), positions and winds in world space where it says so.
    /// </summary>
    public static class Weather
    {
        static IWeather provider;

        /// <summary>The mod that answers, or null.</summary>
        public static IWeather Provider
        {
            get => provider;
            set { provider = value; Kit.Log("Keystone", value != null ? "the weather comes from " + value.Name : "no weather"); }
        }

        /// <summary>Whether a weather mod is answering.</summary>
        public static bool There => provider != null;

        /// <summary>
        /// (Since 0.12.0.) Whether the camera is looking at a set of a mod's own and not
        /// at the world: one of Photo Studio's studios, put up round a craft in flight. Nothing of the weather is drawn then: no rain,
        /// snow, hail, wet ground, fog or cloud (in a storm the white studio came out grey and wet, rain streaking across it). It goes
        /// on round the craft all the same, felt and heard. Kept by the mod whose set it is, every frame the set stands
        /// (KeepIndoors), so that it lapses by itself a frame after.
        /// </summary>
        public static bool Indoors => Time.frameCount - indoorsFrame <= 1;
        static int indoorsFrame = -100;

        /// <summary>The camera is looking at a set of the caller's own this frame, not at the world (see Indoors).</summary>
        public static void KeepIndoors() => indoorsFrame = Time.frameCount;

        /// <summary>
        /// (Since 0.16.0.) Whether the light from all round reaches the scene as the game's own shaders would give it although
        /// another mod has the scene drawn in another order: the Deferred mod, whose own light from all round knows nothing of the
        /// weather, and beside which Natural Light puts the right one in its place. A weather mod may then dim the sun there as in
        /// the game's own order; without it, dimmed, the ground under any cloud is dark all over. Kept by the mod whose light it is,
        /// each frame a camera draws with it (KeepRoundLit), so that it lapses by itself a frame after.
        /// </summary>
        public static bool RoundLit => Time.frameCount - roundFrame <= 1;
        static int roundFrame = -100;

        /// <summary>This frame's light from all round, beside a mod that draws the scene in another order, is the caller's (see RoundLit).</summary>
        public static void KeepRoundLit() => roundFrame = Time.frameCount;

        /// <summary>
        /// (Since 0.16.0.) What a weather mod that draws its own clouds has measured through them, along the way of the craft: handed a
        /// place (world space) and what Shade says there (x the sun's share, y the sky's), it gives both back, put right where it has
        /// measured the sun near there within the last minute or so. For what stands where the craft has been: its trail, whose one
        /// end may lie in a storm and the other in the sun over it. Null where no such mod is at work; cheap enough to ask for a
        /// dozen places a frame (set by the weather mod).
        /// </summary>
        public static Func<CelestialBody, Vector3d, Vector2, Vector2> Measured;

        /// <summary>
        /// (Since 0.16.0.) The light of the clouds all round a place, as the weather mod that draws them has measured it there or near there
        /// in the last minutes: for what stands among clouds, lit by the sunlit walls about it and, over a deck, from below. Handed a
        /// body, a place (world space) and an array of RoundWays colours, it fills them, one for each of the ways RoundWay says: how bright
        /// the clouds that way are by as much as they hide (as light, a white thing facing the sun is 1), and, in alpha, how much of what
        /// lies behind them shows through. It gives back how sure it is of it, 0 (nothing measured near there: go by Shade) to 1. Null where no such
        /// mod is at work. Cheap enough to ask for a few places a frame (set by the weather mod).
        /// </summary>
        public static Func<CelestialBody, Vector3d, Color[], float> Round;
        /// <summary>How many ways round there are (see Round); each is as large a part of the whole as any other.</summary>
        public const int RoundWays = 24;
        /// <summary>
        /// The middle of one of those ways, a unit by east (x), north (y) and up (z) at the place: the first four look up, the next four down;
        /// then four each to the east, the west, the north and the south, of each the first two under level, the other two over it.
        /// </summary>
        public static Vector3 RoundWay(int way)
        {
            float a = (way & 1) == 0 ? -0.5f : 0.5f, b = (way & 2) == 0 ? -0.5f : 0.5f;
            switch (way >> 2)
            {
                case 0: return new Vector3(a, b, 1f).normalized;
                case 1: return new Vector3(a, b, -1f).normalized;
                case 2: return new Vector3(1f, a, b).normalized;
                case 3: return new Vector3(-1f, a, b).normalized;
                case 4: return new Vector3(a, 1f, b).normalized;
                default: return new Vector3(a, -1f, b).normalized;
            }
        }

        /// <summary>A still, clear day (its temperature unknown: 0).</summary>
        public static WeatherHere Clear(CelestialBody body)
        {
            return new WeatherHere { Seeing = 40000f };
        }

        static bool complained;
        static void Complain(Exception ex)
        {
            if (complained) return;
            complained = true;
            Kit.Log("Keystone", "the weather failed (said once): " + ex);
        }

        /// <summary>The weather at a place and time (see IWeather.At).</summary>
        public static WeatherHere At(CelestialBody body, double latitude, double longitude, double ut)
        {
            IWeather p = provider;
            if (p != null && body != null) { try { return p.At(body, latitude, longitude, ut); } catch (Exception ex) { Complain(ex); } }
            return Clear(body);
        }

        /// <summary>The weather where a point in world space is, now (on the game's thread only).</summary>
        public static WeatherHere At(CelestialBody body, Vector3d world)
        {
            if (body == null) return Clear(null);
            return At(body, body.GetLatitude(world), body.GetLongitude(world), Planetarium.GetUniversalTime());
        }

        /// <summary>The wind at a point in world space, gusts and all, world space, metres a second (see IWeather.Wind).</summary>
        public static Vector3d Wind(CelestialBody body, Vector3d world, double ut)
        {
            IWeather p = provider;
            if (p != null && body != null) { try { return p.Wind(body, world, ut); } catch (Exception ex) { Complain(ex); } }
            return Vector3d.zero;
        }

        /// <summary>How much cloud there is at a point, 0 to 1 (see IWeather.Cloud).</summary>
        public static float Cloud(CelestialBody body, double latitude, double longitude, double altitude, double ut)
        {
            IWeather p = provider;
            if (p != null && body != null) { try { return p.Cloud(body, latitude, longitude, altitude, ut); } catch (Exception ex) { Complain(ex); } }
            return 0f;
        }

        /// <summary>The storms and showers near a place (see IWeather.Cells).</summary>
        public static int Cells(CelestialBody body, double latitude, double longitude, double radius, double ut, List<WeatherCell> into)
        {
            IWeather p = provider;
            if (p != null && body != null && into != null) { try { return p.Cells(body, latitude, longitude, radius, ut, into); } catch (Exception ex) { Complain(ex); } }
            return 0;
        }

        /// <summary>How the clouds change the light at a point (see IWeather.Shade).</summary>
        public static WeatherShade Shade(CelestialBody body, Vector3d world, Vector3d toSun, double ut)
        {
            IWeather p = provider;
            if (p != null && body != null) { try { return p.Shade(body, world, toSun, ut); } catch (Exception ex) { Complain(ex); } }
            return WeatherShade.Clear;
        }

        /// <summary>
        /// Raised on the game's thread when a flash of lightning begins (by the weather mod, through Flash), so that what
        /// draws clouds can light them from inside and what lights the scene can flash it (handlers must be instance methods).
        /// </summary>
        public static event Action<WeatherFlash> Flashed;

        /// <summary>
        /// The clouds' own light as a mod that draws them (Natural Weather) has them in the camera's sight just now: their light
        /// (as light, in the game's own measure, the sun on a white surface facing it about 1), by as much as they hide, over the
        /// sky in sight between six and thirty-five degrees above level; how much of that sky they hide (0 to 1); and when it was
        /// last said (Time.unscaledTime; ten seconds old or more, there is none to take). For what lights the air under them: the
        /// haze, rain and fog under an overcast are lit by the deck over them and the ground under them, not by a sky that is not
        /// there.
        /// </summary>
        public static Color CloudLight;
        /// <summary>How much of the sky in sight the clouds hide, 0 to 1 (see CloudLight).</summary>
        public static float CloudLightCover;
        /// <summary>When CloudLight was last said (Time.unscaledTime).</summary>
        public static float CloudLightAt = -1e9f;
        /// <summary>
        /// How many times brighter than their light the weather mod draws its clouds just now, so that a film that takes white down still
        /// shows them white (1: as their light is). CloudLight has it in it, being the clouds as they are drawn; Round has not. For
        /// what is to stand beside them in the picture, as the haze under them does (since 0.16.0).
        /// </summary>
        public static float CloudsShown = 1f;

        /// <summary>
        /// A lightning flash's light on the scene at this moment, as the weather mod that makes the flash lights the scene with
        /// it (as light, in the game's own measure, the sun on a white surface facing it about 1; black between flashes), said
        /// afresh every frame. For what lights a place the scene's own cameras do not draw: the inside of a cockpit, lit through
        /// its windows by the light outside. (After Keystone 0.10.0, as CloudLight: a mod that asks for an older Keystone reads
        /// and writes these in a guarded method of its own.)
        /// </summary>
        public static Color FlashLight;
        /// <summary>The way FlashLight comes from: a unit vector in the scene's frame, towards the flash.</summary>
        public static Vector3 FlashLightFrom = Vector3.up;
        /// <summary>How much of FlashLight comes from all round as well (the sky and the ground a flash lights up), 0 to 1.</summary>
        public static float FlashLightRound;
        /// <summary>The frame FlashLight was said in (Time.frameCount): in any other frame there is none to take.</summary>
        public static int FlashLightFrame = -1;

        /// <summary>The flashes of the last half minute, oldest first.</summary>
        public static IList<WeatherFlash> Recent => recent;
        static readonly List<WeatherFlash> recent = new List<WeatherFlash>();

        /// <summary>For the weather mod: a flash has begun.</summary>
        public static void Flash(WeatherFlash flash)
        {
            recent.Add(flash);
            while (recent.Count > 0 && (recent.Count > 64 || flash.Time - recent[0].Time > 30.0)) recent.RemoveAt(0);
            Action<WeatherFlash> all = Flashed;
            if (all == null) return;
            foreach (Delegate one in all.GetInvocationList())
            {
                try { ((Action<WeatherFlash>)one)(flash); }
                catch (Exception ex) { Complain(ex); }
            }
        }
    }
}
