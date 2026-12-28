using System;
using System.Collections.Generic;
using UnityEngine;

namespace Keystone
{
    // (Fuel, what an engine burns, is in Propellants.cs since 2026-12-23, beside what reads the names of what it takes in.)

    /// <summary>
    /// What the mods that draw an engine's exhaust all need to know of it, kept in one place so that they agree:
    /// what it burns, where the mouth of each nozzle really is and how wide, and how hard it is burning.
    /// </summary>
    public static class Engines
    {
        /// <summary>
        /// The game has one fuel for every liquid rocket engine, and its engines are plainly not all alike: so
        /// which of the real fuels each of the game's own engines is taken as burning is set down here, by the
        /// engine it was modelled on. (Anyone's config can say otherwise, or say it for other engines: see Told.)
        /// </summary>
        static readonly Dictionary<string, Fuel> Stock = new Dictionary<string, Fuel>
        {
            { "liquidEngine", Fuel.Kerosene }, { "liquidEngine.v2", Fuel.Kerosene }, { "liquidEngine2", Fuel.Kerosene }, { "liquidEngine2.v2", Fuel.Kerosene }, { "liquidEngineMainsail.v2", Fuel.Kerosene },
            { "Size2LFB", Fuel.Kerosene }, { "Size2LFB.v2", Fuel.Kerosene }, { "LiquidEngineKE-1", Fuel.Kerosene }, { "LiquidEngineRK-7", Fuel.Kerosene }, { "LiquidEngineRV-1", Fuel.Kerosene },
            { "SSME", Fuel.Hydrogen }, { "Size3EngineCluster", Fuel.Hydrogen }, { "Size3AdvancedEngine", Fuel.Hydrogen }, { "engineLargeSkipper.v2", Fuel.Hydrogen }, { "LiquidEngineRE-I2", Fuel.Hydrogen },
            { "toroidalAerospike", Fuel.Hydrogen }, { "RAPIER", Fuel.Hydrogen },
            { "liquidEngine3.v2", Fuel.Storable }, { "liquidEngine2-2.v2", Fuel.Storable }, { "liquidEngineMini.v2", Fuel.Storable }, { "microEngine.v2", Fuel.Storable }, { "radialEngineMini.v2", Fuel.Storable },
            { "smallRadialEngine", Fuel.Storable }, { "smallRadialEngine.v2", Fuel.Storable }, { "radialLiquidEngine1-2", Fuel.Storable }, { "LiquidEngineRE-J10", Fuel.Storable }, { "LiquidEngineLV-T91", Fuel.Storable },
            { "LiquidEngineLV-TX87", Fuel.Storable },
        };

        /// <summary>What configs say: ENGINE_FLAMES { ENGINE { part = the part's name; flame = kerosene, hydrogen, methane, storable, solid, mono, reactor, or none } }.</summary>
        static Dictionary<string, Fuel> told;
        static Dictionary<string, Fuel> Told()
        {
            if (told != null) return told;
            told = new Dictionary<string, Fuel>();
            try
            {
                foreach (ConfigNode node in GameDatabase.Instance.GetConfigNodes("ENGINE_FLAMES"))
                    foreach (ConfigNode one in node.GetNodes("ENGINE"))
                    {
                        string part = (one.GetValue("part") ?? "").Trim().Replace('_', '.'), flame = (one.GetValue("flame") ?? "").Trim();
                        if (part.Length == 0) continue;
                        if (!Enum.TryParse(flame, true, out Fuel fuel)) { Kit.Log("Engines", "A config names a flame \"" + flame + "\" for " + part + ": there is none of that name."); continue; }
                        told[part] = fuel;
                    }
            }
            catch (Exception ex) { Kit.Log("Engines", "The configs' ENGINE_FLAMES could not be read: " + ex.Message); }
            return told;
        }

        /// <summary>
        /// What an engine is taken as burning: what a config says of its part; or by what it takes in (Propellants reads each
        /// name), and for the game's one rocket fuel by which engine it is; or nothing, for the kinds whose exhaust is left to
        /// the game or to other mods (jets, electric engines, cold gas, anything not known). Until 2026-12-23 only a short list
        /// of names was known exactly, and an engine taking in any other (a player's Merlin burning "Subcooled RP-1" with
        /// "CooledLOX", or one of Real Fuels' with a pressurant) had no flame and no smoke from these mods at all.
        /// </summary>
        public static Fuel Burns(ModuleEngines engine, string part)
        {
            if (part != null && Told().TryGetValue(part, out Fuel said)) return said;
            took.Clear();
            bool plain = true;
            foreach (Propellant p in engine.propellants)
            {
                took.Add(Propellants.What(p.name));
                if (!Plain.Contains(p.name)) plain = false;
            }
            Fuel stock = part != null && Stock.TryGetValue(part, out Fuel known) ? known : Fuel.None;
            float vacuum = engine.atmosphereCurve != null ? engine.atmosphereCurve.Evaluate(0f) : 300f, sea = engine.atmosphereCurve != null ? engine.atmosphereCurve.Evaluate(1f) : 250f;
            Fuel fuel = Propellants.EngineBurns(took, stock, vacuum, sea);
            if (!plain) Say(engine, part, fuel);
            return fuel;
        }

        static readonly List<Stuff> took = new List<Stuff>();

        /// <summary>The names every mod here knew before 2026-12-23: an engine taking in only these is not written of in the log.</summary>
        static readonly HashSet<string> Plain = new HashSet<string>
        {
            "LiquidFuel", "Oxidizer", "LqdOxygen", "LOX", "SolidFuel", "HTPB", "PBAN", "MonoPropellant", "Hydrazine", "HTP", "LqdHydrogen", "LH2",
            "LqdMethane", "Methane", "Methalox", "Kerosene", "RP-1", "Aerozine50", "MMH", "UDMH", "NTO", "MON3", "ElectricCharge", "IntakeAir", "IntakeAtm", "XenonGas",
        };

        static readonly HashSet<string> noted = new HashSet<string>();

        /// <summary>Once a game for each engine taking in a name not on the plain list: what it was read as, in the log, so that a
        /// player asking why an engine has no flame (or the wrong one) can be answered, and a config can put it right.</summary>
        static void Say(ModuleEngines engine, string part, Fuel fuel)
        {
            string key = (part ?? "?") + "/" + (engine.engineID ?? "");
            if (noted.Count > 2000 || !noted.Add(key)) return;
            var names = new List<string>();
            foreach (Propellant p in engine.propellants) names.Add(p.name + " (" + Propellants.What(p.name).ToString().ToLowerInvariant() + ")");
            string what = fuel == Fuel.None ? "no fire of these mods' own: the game's exhaust is left (a config can say what it burns: ENGINE_FLAMES { ENGINE { part = " + (part ?? "?") + "  flame = kerosene } })"
                                            : "burning as " + fuel.ToString().ToLowerInvariant();
            Kit.Log("Engines", (part ?? "an engine") + (string.IsNullOrEmpty(engine.engineID) ? "" : " (" + engine.engineID + ")") + " takes in " + string.Join(", ", names.ToArray()) + ": " + what);
        }

        /// <summary>A nozzle's radius in metres for each root of a kilonewton of thrust, where the model cannot be measured.</summary>
        public const float Rule = 0.0245f;

        /// <summary>
        /// A nozzle's radius, from how hard it pushes (share: its part of the engine's thrust): the push is the
        /// pressure at its mouth times the mouth's area, more or less, so the radius goes as the root of the
        /// thrust; and an engine made for a vacuum (much better there than at sea level) has a wider mouth for
        /// the same push.
        /// </summary>
        public static float Guess(ModuleEngines engine, float share)
        {
            float vacuum = engine.atmosphereCurve != null ? engine.atmosphereCurve.Evaluate(0f) : 300f, sea = engine.atmosphereCurve != null ? Mathf.Max(engine.atmosphereCurve.Evaluate(1f), 1f) : 250f;
            float bell = Mathf.Clamp(Mathf.Sqrt(vacuum / sea) / 1.06f, 1f, 2.2f);
            return Mathf.Clamp(Rule * Mathf.Sqrt(Mathf.Max(engine.maxThrust * share, 0.05f)) * bell, 0.03f, 4f);
        }

        static readonly List<Vector3> corners = new List<Vector3>();

        /// <summary>
        /// The mouth of a nozzle, measured from the engine's own model: how far along the jet's line the model
        /// reaches near that line (the rim of the bell), and how wide it is there. The game says where an engine
        /// pushes from, which can be half a metre up inside the bell or below it. Where the model cannot be
        /// read, or gives something a nozzle could not be, this says no, and the guess from the thrust stands.
        /// (whole: for a part that is only a pattern, not in the world, where what is switched off is found by hand.)
        /// </summary>
        public static bool Mouth(Part part, Transform nozzle, IList<Transform> all, float guess, out float radius, out float rim, bool whole = false)
        {
            // (each nozzle measured once for all the mods that ask, the flames and the smoke: reading a model is a few milliseconds,
            // and it was done at the moment the engine first burned, by each of them)
            if (!whole && nozzle != null && measured.TryGetValue(nozzle, out Measured m) && m.Guess == guess) { radius = m.Radius; rim = m.Rim; return m.Ok; }
            bool ok = Measure(part, nozzle, all, guess, out radius, out rim, whole);
            if (!whole && nozzle != null)
            {
                if (measured.Count > 4000) Tidy();
                measured[nozzle] = new Measured { Guess = guess, Radius = radius, Rim = rim, Ok = ok };
            }
            return ok;
        }

        struct Measured { public float Guess, Radius, Rim; public bool Ok; }
        static readonly Dictionary<Transform, Measured> measured = new Dictionary<Transform, Measured>();

        static void Tidy()
        {
            var gone = new List<Transform>();
            foreach (Transform t in measured.Keys) if (t == null) gone.Add(t);
            foreach (Transform t in gone) measured.Remove(t);
            if (measured.Count > 4000) measured.Clear();
        }

        /// <summary>The part a piece of a model belongs to: the nearest part up from it (by hand: Unity's own way finds none in a part that
        /// is only a pattern, whose objects are switched off).</summary>
        static Part OwnerOf(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                Part p = t.GetComponent<Part>();
                if (p != null) return p;
            }
            return null;
        }

        static bool Measure(Part part, Transform nozzle, IList<Transform> all, float guess, out float radius, out float rim, bool whole)
        {
            radius = guess; rim = 0f;
            Vector3 from = nozzle.position, along = nozzle.forward;
            // (what is this nozzle's and not its neighbour's: within reach of its line)
            float reach = guess * 3.4f;
            if (all != null)
                foreach (Transform other in all)
                {
                    // (a nozzle that is switched off belongs to another look of the engine, and is not there)
                    if (other == null || other == nozzle || (!whole && !other.gameObject.activeInHierarchy)) continue;
                    Vector3 to = other.position - from;
                    float apart = (to - along * Vector3.Dot(to, along)).magnitude;
                    if (apart > 0.05f) reach = Mathf.Min(reach, apart * 0.5f);
                }
            var cast = new List<Transform>();
            foreach (ModuleJettison shroud in part.FindModulesImplementing<ModuleJettison>())
            {
                if (shroud == null) continue;
                if (shroud.jettisonTransform != null) cast.Add(shroud.jettisonTransform);
                foreach (string name in (shroud.jettisonName ?? "").Split(','))
                    if (name.Trim().Length > 0) cast.AddRange(part.FindModelTransforms(name.Trim()));
            }
            float far = float.NegativeInfinity;
            var seen = new List<Vector2>();
            foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(whole))
            {
                Mesh mesh = filter.sharedMesh;
                Renderer drawn = filter.GetComponent<Renderer>();
                if (mesh == null || !mesh.isReadable || drawn == null || !drawn.enabled) continue;
                // (the part's own model, and not the parts hung on it, which are within its object too: a decoupler under an engine
                // and the whole stage below it, which a nozzle measured on the pad took for its bell; since 2026-10-18)
                if (OwnerOf(filter.transform) != part) continue;
                // (the engine itself is solid: flames, glows and such that others have hung on it are not)
                Material m = drawn.sharedMaterial;
                if (m == null || m.renderQueue >= 2500 || (m.shader != null && m.shader.name.StartsWith("Waterfall", StringComparison.Ordinal))) continue;
                bool shed = false;
                foreach (Transform t in cast) if (filter.transform.IsChildOf(t)) shed = true;
                if (shed) continue;
                if (whole)
                {
                    bool off = false;
                    for (Transform t = filter.transform; t != null && t != part.transform; t = t.parent) if (!t.gameObject.activeSelf) off = true;
                    if (off) continue;
                }
                Matrix4x4 place = filter.transform.localToWorldMatrix;
                mesh.GetVertices(corners);
                for (int i = 0; i < corners.Count; i++)
                {
                    Vector3 at = place.MultiplyPoint3x4(corners[i]) - from;
                    float z = Vector3.Dot(at, along), r = (at - along * z).magnitude;
                    if (r > reach) continue;
                    seen.Add(new Vector2(z, r));
                    if (z > far) far = z;
                }
            }
            corners.Clear();
            if (seen.Count < 8) return false;
            float slab = Mathf.Max(0.02f, guess * 0.1f), widest = 0f;
            foreach (Vector2 one in seen) if (one.x > far - slab && one.y > widest) widest = one.y;
            if (widest < guess * 0.2f || widest > guess * 2.2f || far < -guess * 4f || far > guess * 10f) return false;
            radius = widest; rim = far;
            return true;
        }

        /// <summary>
        /// Set by a mod that measures the nozzles of the craft being flown (Mouth) as its engines first burn (the flames, the
        /// smoke): they are then measured ahead, from a few seconds into the flight, an engine a frame (Keystone's Host calls
        /// Ahead), so that a lift-off is not held up by it. Not the engines whose model moves before they fire (a bell that
        /// unfolds, an animated part): those are measured as they first burn, as before.
        /// </summary>
        public static bool MeasureAhead;

        static Vessel aheadOf;
        static int aheadParts;
        static float aheadFrom;
        static readonly List<Part> aheadQueue = new List<Part>();

        /// <summary>(Keystone's Host, once a frame.) The craft being flown's nozzles measured ahead of time, an engine a frame.</summary>
        internal static void Ahead()
        {
            if (!MeasureAhead || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready) return;
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || v.packed || v.parts == null) return;
            if (v != aheadOf || v.parts.Count != aheadParts)
            {
                aheadOf = v; aheadParts = v.parts.Count; aheadFrom = Time.time + 2f;
                aheadQueue.Clear();
                foreach (Part p in v.parts) if (p != null && p.FindModuleImplementing<ModuleEngines>() != null) aheadQueue.Add(p);
                return;
            }
            if (aheadQueue.Count == 0 || Time.time < aheadFrom) return;
            Part part = aheadQueue[aheadQueue.Count - 1];
            aheadQueue.RemoveAt(aheadQueue.Count - 1);
            if (part == null || Moves(part)) return;
            try
            {
                foreach (ModuleEngines engine in part.FindModulesImplementing<ModuleEngines>())
                {
                    IList<Transform> all = engine.thrustTransforms;
                    if (all == null) continue;
                    for (int n = 0; n < all.Count; n++)
                    {
                        Transform nozzle = all[n];
                        if (nozzle == null || !nozzle.gameObject.activeInHierarchy) continue;
                        // (the share and the guess as the flames and the smoke make them, so that what is kept is what they ask for)
                        float share = engine.thrustTransformMultipliers != null && n < engine.thrustTransformMultipliers.Count ? engine.thrustTransformMultipliers[n] : 1f / all.Count;
                        Mouth(part, nozzle, all, Guess(engine, share), out float radius, out float rim);
                    }
                }
            }
            catch (Exception) { }
        }

        /// <summary>Whether a part's model moves before its engine fires: a bell that unfolds, or anything else animated by the part.</summary>
        static bool Moves(Part part)
        {
            foreach (PartModule m in part.Modules)
            {
                if (m == null) continue;
                string kind = m.GetType().Name;
                if (kind.IndexOf("Deploy", StringComparison.Ordinal) >= 0 || m is ModuleAnimateGeneric) return true;
            }
            return false;
        }

        /// <summary>
        /// How hard an engine is burning, 0 to 1: how much it burns of what it could, not how hard it pushes (a
        /// vacuum engine in thick air pushes little, and burns as much as ever).
        /// </summary>
        public static float Running(ModuleEngines e)
        {
            if (!e.EngineIgnited || e.flameout || e.finalThrust <= 0f || e.maxThrust <= 0f) return 0f;
            float best = e.atmosphereCurve != null ? e.atmosphereCurve.Evaluate(0f) : 0f;
            return Mathf.Clamp01(e.finalThrust / e.maxThrust * (best > 0f && e.realIsp > 0f ? best / e.realIsp : 1f));
        }

        /// <summary>How long the flame of a nozzle of this radius is at full burn in thick air, metres: where its smoke begins.</summary>
        public static float Flame(Fuel fuel, float radius) => radius * 44f * (fuel == Fuel.Solid ? 1.15f : fuel == Fuel.Mono ? 0.7f : 1f);
    }
}
