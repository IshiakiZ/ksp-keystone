using System;
using System.Collections.Generic;
using System.Text;

namespace Keystone
{
    /// <summary>What a rocket engine burns, as far as what comes out of it goes: its flame, and its smoke.</summary>
    public enum Fuel { None, Kerosene, Hydrogen, Methane, Storable, Solid, Mono, Reactor }

    /// <summary>What a resource is, as far as fire and smoke go: see Propellants.What.</summary>
    public enum Stuff
    {
        /// <summary>A name that says nothing these mods can read.</summary>
        Unknown,
        /// <summary>Electric charge: an engine may draw it, nothing burns it.</summary>
        Charge,
        /// <summary>Air, taken in by a jet.</summary>
        Air,
        /// <summary>An electric engine's propellant: xenon, argon, krypton, lithium, iodine.</summary>
        Electric,
        /// <summary>A fusion or antimatter engine's: drawn by the mods that make those engines.</summary>
        Exotic,
        /// <summary>A reactor's fuel (uranium and the like): it heats an engine's propellant and is not itself let out.</summary>
        Nuclear,
        /// <summary>What does not burn: a cold-gas thruster's gas, a tank's pressurant (nitrogen, helium), a heat shield's ablator.</summary>
        Inert,
        /// <summary>Water, or steam.</summary>
        Water,
        /// <summary>Ore, rock, regolith.</summary>
        Ore,
        /// <summary>Liquid oxygen, however it is kept (cooled, densified, subcooled), or fluorine: an oxidiser that boils away when spilt.</summary>
        Oxygen,
        /// <summary>An oxidiser that keeps: the game's own Oxidizer, nitrogen tetroxide (MON), the nitric acids.</summary>
        Oxidiser,
        /// <summary>Hydrogen peroxide: an oxidiser beside a fuel, a monopropellant alone.</summary>
        Peroxide,
        /// <summary>Nitrous oxide: an oxidiser (a hybrid motor's), a monopropellant alone.</summary>
        Nitrous,
        /// <summary>The game's one liquid fuel, which stands for whichever real fuel the engine burning it was modelled on.</summary>
        LiquidFuel,
        /// <summary>A fuel by a name that says no more than that it is one ("RocketFuel", Karbonite).</summary>
        SomeFuel,
        /// <summary>Kerosene and its kin: RP-1, Syntin, jet fuel.</summary>
        Kerosene,
        /// <summary>The alcohols: ethanol, methanol.</summary>
        Alcohol,
        Hydrogen,
        /// <summary>Methane and the light hydrocarbons: ethane, propane.</summary>
        Methane,
        Ammonia,
        /// <summary>The fuels that keep, but plain hydrazine: Aerozine 50, MMH, UDMH, the amines, the boranes.</summary>
        Storable,
        /// <summary>Hydrazine itself: a storable fuel beside an oxidiser, a monopropellant alone.</summary>
        Hydrazine,
        /// <summary>The game's monopropellant.</summary>
        Mono,
        /// <summary>Solid propellant: a grain with its oxidiser in it.</summary>
        Solid,
        /// <summary>Kerosene and oxygen in one resource.</summary>
        Kerolox,
        /// <summary>Hydrogen and oxygen in one resource.</summary>
        Hydrolox,
        /// <summary>Methane and oxygen in one resource.</summary>
        Methalox,
    }

    /// <summary>
    /// (Since 2026-12-23, for a player's Merlin burning "Subcooled RP-1" with "CooledLOX", which drew no flame and no smoke.)
    /// What a resource is, read from its name, for every mod here that asks: the game's own few, and the many that other mods
    /// bring (Real Fuels, the Community Resource Pack, Cryo Tanks, a parts pack's own). Until then each mod knew a short list of
    /// names exactly, and an engine taking in one it did not know was left with the game's exhaust alone. A name is read
    /// loosely: in any case, its words split where its case changes or at anything not a letter or a digit, so that
    /// "Subcooled RP-1", "CooledLOX", "LOX-Densified" and "LqdOxygen" are all read for what they are. Volumetric Explosions
    /// keeps a copy of this (its PropellantNames.cs, made from this file by tools/dev/propellants_sync.py), as it stands alone.
    /// </summary>
    public static class Propellants
    {
        static readonly Dictionary<string, Stuff> read = new Dictionary<string, Stuff>();
        static readonly object guard = new object();

        /// <summary>What a resource is, by its name (each name read once).</summary>
        public static Stuff What(string name)
        {
            if (string.IsNullOrEmpty(name)) return Stuff.Unknown;
            lock (guard)
            {
                if (read.TryGetValue(name, out Stuff known)) return known;
                Stuff stuff = Read(name);
                if (read.Count < 4096) read[name] = stuff;
                return stuff;
            }
        }

        /// <summary>Whether it is an oxidiser, alone or mixed with its fuel.</summary>
        public static bool IsOxidiser(Stuff s) => s == Stuff.Oxygen || s == Stuff.Oxidiser || s == Stuff.Peroxide || s == Stuff.Nitrous || IsMixed(s);

        /// <summary>Whether it is a fuel that burns with an oxidiser (or in air), alone or mixed with its oxidiser.</summary>
        public static bool IsFuel(Stuff s) => s == Stuff.LiquidFuel || s == Stuff.SomeFuel || s == Stuff.Kerosene || s == Stuff.Alcohol || s == Stuff.Hydrogen
                                              || s == Stuff.Methane || s == Stuff.Ammonia || s == Stuff.Storable || s == Stuff.Hydrazine || IsMixed(s);

        /// <summary>Whether it is fuel and oxidiser in one resource.</summary>
        public static bool IsMixed(Stuff s) => s == Stuff.Kerolox || s == Stuff.Hydrolox || s == Stuff.Methalox;

        /// <summary>Whether it is kept cold and boils away when spilt: liquid oxygen, hydrogen, methane.</summary>
        public static bool IsCold(Stuff s) => s == Stuff.Oxygen || s == Stuff.Hydrogen || s == Stuff.Methane || IsMixed(s);

        /// <summary>Whether it burns, or goes off, with nothing else: a monopropellant, a solid, or fuel mixed with its oxidiser.</summary>
        public static bool BurnsAlone(Stuff s) => s == Stuff.Mono || s == Stuff.Solid || s == Stuff.Hydrazine || s == Stuff.Peroxide || s == Stuff.Nitrous || IsMixed(s);

        /// <summary>Whether it can feed a fire at all (a name not known is taken as one that can, as it always was).</summary>
        public static bool CanBurn(Stuff s) => !(s == Stuff.Charge || s == Stuff.Air || s == Stuff.Electric || s == Stuff.Exotic || s == Stuff.Nuclear
                                                 || s == Stuff.Inert || s == Stuff.Water || s == Stuff.Ore);

        // ---- reading a name

        static Stuff Read(string name)
        {
            string j = Joined(name);
            if (j.Length == 0) return Stuff.Unknown;
            List<string> w = Words(name);
            // The game's own, as they are.
            switch (j)
            {
                case "liquidfuel": return Stuff.LiquidFuel;
                case "oxidizer": case "oxidiser": return Stuff.Oxidiser;
                case "monopropellant": return Stuff.Mono;
                case "solidfuel": return Stuff.Solid;
                case "electriccharge": return Stuff.Charge;
                case "intakeair": case "intakeatm": return Stuff.Air;
                case "xenongas": return Stuff.Electric;
                case "ore": return Stuff.Ore;
                case "ablator": return Stuff.Inert;
            }
            if (Has(j, "intake")) return Stuff.Air;
            if (Has(j, "electriccharge") || Has(j, "electricity")) return Stuff.Charge;
            // Fuel and oxidiser mixed in one resource.
            if (Has(j, "hydrolox")) return Stuff.Hydrolox;
            if (Has(j, "kerolox")) return Stuff.Kerolox;
            if (Has(j, "methalox")) return Stuff.Methalox;
            // The oxidisers. (Peroxide and the tetroxide before hydrogen, nitrogen and oxygen, whose names are in theirs.)
            if (Has(j, "peroxide") || Is(w, j, "htp") || Is(w, j, "h2o2")) return Stuff.Peroxide;
            if (Has(j, "tetroxide") || Has(j, "n2o4") || Is(w, j, "nto") || Mon(j) || Has(j, "irfna") || Has(j, "wfna") || Has(j, "nitricacid")
                || Has(j, "fluoride") || Is(w, j, "clf3") || Is(w, j, "clf5") || Is(w, j, "n2f4")
                || Is(w, j, "ak20") || Is(w, j, "ak27") || Is(w, j, "ak20i") || Is(w, j, "ak27i") || Is(w, j, "ak20f") || Is(w, j, "ak27p")
                || Is(w, j, "salbei")) return Stuff.Oxidiser;
            if (Has(j, "nitrous") || Is(w, j, "n2o")) return Stuff.Nitrous;
            if (Has(j, "oxygen") || Has(j, "fluorine") || Has(j, "flox") || Is(w, j, "lox") || Affix(j, "lox") || Is(w, j, "lo2") || Is(w, j, "gox")
                || Is(w, j, "o2") || Is(w, j, "lf2") || Is(w, j, "f2")) return Stuff.Oxygen;
            if (Has(j, "oxidizer") || Has(j, "oxidiser") || Has(j, "oxidant") || Is(w, j, "ox")) return Stuff.Oxidiser;
            // What fusion, antimatter and fission engines use (before hydrogen and helium, whose names are in some of theirs).
            if (Has(j, "antimatter") || Has(j, "antihydrogen") || Has(j, "fusion") || Has(j, "deuterium") || Has(j, "tritium") || Has(j, "helium3")
                || Is(w, j, "he3")) return Stuff.Exotic;
            if (Has(j, "uranium") || Has(j, "plutonium") || Has(j, "thorium") || Has(j, "nuclearfuel") || Has(j, "fissile") || Has(j, "depleted")) return Stuff.Nuclear;
            if (Has(j, "xenon") || Has(j, "argon") || Has(j, "krypton") || Has(j, "lithium") || Has(j, "iodine") || Has(j, "bismuth") || Has(j, "caesium")
                || Has(j, "cesium") || Has(j, "mercury")) return Stuff.Electric;
            // (water before the fuels: "H2O" is not hydrogen)
            if (Has(j, "water") || Has(j, "steam") || Affix(j, "h2o")) return Stuff.Water;
            // The fuels.
            if (j == "hydrazine" || j == "lqdhydrazine" || j == "n2h4" || j == "anhydroushydrazine") return Stuff.Hydrazine;
            if (Has(j, "hydrazine") || Has(j, "aerozine") || Is(w, j, "mmh") || Is(w, j, "udmh") || Is(w, j, "uh25") || Is(w, j, "a50") || Has(j, "tonka")
                || Has(j, "hydyne") || Has(j, "xylidine") || Has(j, "triethylamine") || Has(j, "aniline") || Has(j, "furfuryl") || Has(j, "borane")
                || Is(w, j, "teateb") || Is(w, j, "tg02") || Is(w, j, "deta") || Has(j, "anfa") || Is(w, j, "mhf3") || Is(w, j, "visol")
                || Is(w, j, "pb1")) return Stuff.Storable;
            if (Has(j, "hydrogen") || Is(w, j, "lh2") || Affix(j, "lh2") || Is(w, j, "slh2") || Is(w, j, "gh2") || Is(w, j, "h2")) return Stuff.Hydrogen;
            if (Has(j, "methane") || Has(j, "ethane") || Has(j, "propane") || Has(j, "butane") || Has(j, "ethylene") || Has(j, "propylene")
                || Is(w, j, "lng") || Is(w, j, "ch4") || Is(w, j, "lch4") || Is(w, j, "c3h8")) return Stuff.Methane;
            if (Has(j, "ammonia") || Is(w, j, "nh3")) return Stuff.Ammonia;
            if (Has(j, "kerosene") || Has(j, "kerosine") || Has(j, "paraffin") || Has(j, "syntin") || Has(j, "gasoline") || Has(j, "petrol") || Has(j, "diesel")
                || Has(j, "turpentine") || Has(j, "avgas") || Has(j, "jetfuel") || Is(w, j, "rp1") || Is(w, j, "rp2") || Affix(j, "rp1") || Affix(j, "rp2")
                || Is(w, j, "rg1") || Has(j, "jeta") || Is(w, j, "jp4") || Is(w, j, "jp5") || Is(w, j, "jp7") || Is(w, j, "jp8")
                || Is(w, j, "jp10")) return Stuff.Kerosene;
            if (Has(j, "ethanol") || Has(j, "methanol") || Has(j, "alcohol") || Has(j, "propanol")) return Stuff.Alcohol;
            if (Has(j, "solid") || Is(w, j, "htpb") || Is(w, j, "pban") || Is(w, j, "pspc") || Is(w, j, "ngnc") || Is(w, j, "ctpb") || Is(w, j, "pbaa")
                || Is(w, j, "apcp") || Is(w, j, "pbct") || Is(w, j, "cmdb") || Is(w, j, "pupe") || Has(j, "perchlorate") || Has(j, "doublebase") || Has(j, "cordite")
                || Has(j, "gunpowder") || Has(j, "blackpowder")) return Stuff.Solid;
            // (the "green" monopropellants too: ASCENT, which is AF-M315E, LMP-103S; and Cavea-B)
            if (Has(j, "monoprop") || j == "mono" || j == "ascent" || Has(j, "afm315e") || Has(j, "lmp103s") || Has(j, "cavea")) return Stuff.Mono;
            // What does not burn.
            if (Has(j, "nitrogen") || Has(j, "helium") || Has(j, "carbondioxide") || Has(j, "neon") || Is(w, j, "co2") || Is(w, j, "n2") || Is(w, j, "gn2")
                || Is(w, j, "ghe") || Has(j, "ablator") || Has(j, "coldgas") || Has(j, "pressurant")) return Stuff.Inert;
            if (Is(w, j, "ore") || Has(j, "regolith") || Is(w, j, "rock") || Is(w, j, "rocks") || Is(w, j, "dirt") || Is(w, j, "metal") || Is(w, j, "metals") || Has(j, "gypsum") || Has(j, "minerals")) return Stuff.Ore;
            if (Has(j, "fuel") || Has(j, "karbonite")) return Stuff.SomeFuel;
            return Stuff.Unknown;
        }

        /// <summary>The name in lower case, its letters and digits only ("Subcooled RP-1": subcooledrp1).</summary>
        static string Joined(string name)
        {
            var b = new StringBuilder(name.Length);
            foreach (char c in name) if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        /// <summary>
        /// The name's words, in lower case: split at anything not a letter or a digit, and where the case changes ("CooledLOX":
        /// cooled, lox; "LOXSubcooled": lox, subcooled; "LH2Densified": lh2, densified); and a short word with the number that
        /// follows it taken together as well ("RP-1": rp, 1, and rp1).
        /// </summary>
        static List<string> Words(string name)
        {
            var words = new List<string>();
            var b = new StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (!char.IsLetterOrDigit(c)) { Flush(words, b); continue; }
                if (b.Length > 0 && char.IsUpper(c))
                {
                    char before = name[i - 1];
                    bool acronymEnds = char.IsUpper(before) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                    if (char.IsLower(before) || char.IsDigit(before) || acronymEnds) Flush(words, b);
                }
                b.Append(char.ToLowerInvariant(c));
            }
            Flush(words, b);
            int n = words.Count;
            for (int i = 0; i + 1 < n; i++)
                if (Number(words[i + 1]) && !Number(words[i]) && words[i].Length <= 4) words.Add(words[i] + words[i + 1]);
            return words;
        }

        static void Flush(List<string> words, StringBuilder b)
        {
            if (b.Length > 0) { words.Add(b.ToString()); b.Length = 0; }
        }

        static bool Number(string s)
        {
            if (s.Length == 0) return false;
            foreach (char c in s) if (!char.IsDigit(c)) return false;
            return true;
        }

        static bool Has(string joined, string part) => joined.IndexOf(part, StringComparison.Ordinal) >= 0;

        /// <summary>Whether a short name is one of the words, or the whole name.</summary>
        static bool Is(List<string> words, string joined, string word) => joined == word || words.Contains(word);

        /// <summary>Whether the whole name begins or ends with it ("CooledLOX", "SubcooledRP1", "LOXD"): for the few short names that
        /// other words are put before or after.</summary>
        static bool Affix(string joined, string part) => joined.StartsWith(part, StringComparison.Ordinal) || joined.EndsWith(part, StringComparison.Ordinal);

        /// <summary>The mixed oxides of nitrogen, MON-3, MON-25 and so on.</summary>
        static bool Mon(string joined) => joined.Length > 3 && joined.StartsWith("mon", StringComparison.Ordinal) && char.IsDigit(joined[3]);

        // ---- engines (Keystone's only: Volumetric Explosions' copy ends above)

        /// <summary>
        /// What an engine burns, from what it takes in: took, what each of its propellants is; stock, what the game's own liquid
        /// fuel with its oxidiser is taken as in this engine (from the engine it was modelled on), or None where nobody has said;
        /// vacuum and sea, its specific impulse there, for a guess where nothing else tells. None for engines whose exhaust is
        /// left to the game or to other mods: jets, electric engines, fusion and antimatter, cold gas, anything not known.
        /// </summary>
        public static Fuel EngineBurns(IList<Stuff> took, Fuel stock, float vacuum, float sea)
        {
            bool air = false, theirs = false, oxidiser = false, liquid = false, some = false, kerosene = false, hydrogen = false, methane = false,
                 ammonia = false, storable = false, hydrazine = false, mono = false, solid = false, burnsAlone = false, unknown = false;
            for (int i = 0; i < took.Count; i++)
            {
                switch (took[i])
                {
                    case Stuff.Air: air = true; break;
                    case Stuff.Electric: case Stuff.Exotic: theirs = true; break;
                    case Stuff.Oxygen: case Stuff.Oxidiser: oxidiser = true; break;
                    case Stuff.Peroxide: case Stuff.Nitrous: oxidiser = true; burnsAlone = true; break;
                    case Stuff.LiquidFuel: liquid = true; break;
                    case Stuff.SomeFuel: some = true; break;
                    case Stuff.Kerosene: case Stuff.Alcohol: kerosene = true; break;
                    case Stuff.Hydrogen: hydrogen = true; break;
                    case Stuff.Methane: methane = true; break;
                    case Stuff.Ammonia: ammonia = true; break;
                    case Stuff.Storable: storable = true; break;
                    case Stuff.Hydrazine: hydrazine = true; break;
                    case Stuff.Mono: mono = true; break;
                    case Stuff.Solid: solid = true; break;
                    case Stuff.Kerolox: kerosene = true; oxidiser = true; break;
                    case Stuff.Hydrolox: hydrogen = true; oxidiser = true; break;
                    case Stuff.Methalox: methane = true; oxidiser = true; break;
                    case Stuff.Unknown: unknown = true; break;
                    // (electric charge, a reactor's fuel, a pressurant: they make nothing to see)
                }
            }
            if (air || theirs) return Fuel.None;
            bool fuel = liquid || some || kerosene || hydrogen || methane || ammonia || storable || hydrazine;
            // (a solid grain burnt with a liquid oxidiser is a hybrid motor: rubber burnt in oxygen or nitrous, sooty as kerosene)
            if (solid) return oxidiser && !fuel ? Fuel.Kerosene : Fuel.Solid;
            // (hydrogen, methane or ammonia with no oxidiser: heated by a reactor and let out)
            if (hydrogen) return oxidiser ? Fuel.Hydrogen : Fuel.Reactor;
            if (methane) return oxidiser ? Fuel.Methane : Fuel.Reactor;
            if (ammonia) return oxidiser ? Fuel.Methane : Fuel.Reactor;
            if (kerosene) return Fuel.Kerosene;
            if (storable) return Fuel.Storable;
            if (hydrazine) return oxidiser ? Fuel.Storable : Fuel.Mono;
            if (liquid) return oxidiser ? (stock != Fuel.None ? stock : StockGuess(vacuum, sea)) : Fuel.Reactor;
            if (mono) return oxidiser ? Fuel.Storable : Fuel.Mono;
            if (some) return oxidiser ? Guess(vacuum, sea) : Fuel.None;
            if (burnsAlone) return Fuel.Mono;                // (peroxide or nitrous alone, broken down over a catalyst)
            if (unknown && oxidiser) return Guess(vacuum, sea);
            return Fuel.None;
        }

        /// <summary>The game's liquid fuel and oxidiser in an engine nobody has named: one made for a vacuum (much better there than at
        /// sea level) is taken for a small upper-stage engine burning the fuels that keep, any other for kerosene.</summary>
        public static Fuel StockGuess(float vacuum, float sea) => sea < vacuum * 0.6f ? Fuel.Storable : Fuel.Kerosene;

        /// <summary>A fuel nobody knows burnt with an oxidiser that is known: as the stock guess, but only hydrogen gives a vacuum
        /// specific impulse of 400 s and more.</summary>
        public static Fuel Guess(float vacuum, float sea) => vacuum >= 400f ? Fuel.Hydrogen : StockGuess(vacuum, sea);
    }
}
