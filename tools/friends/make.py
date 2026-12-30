"""make.py FACTS.json: Keystone's list of other people's mods that go well with its own (src/Keystone/Friends.cs), written out of the facts gathered
about them (CKAN's names, versions, sizes and SHA-256; each zip on its makers' own GitHub releases): src/Keystone/friends.json, which Keystone reads
from the public repository, and src/Keystone/FriendsList.cs, the same list inside the library for where it may not look online.

What a zip holds and where it goes is said as CKAN says it: find (the topmost folder of that name), path (exactly that), file (a loose file, * for any
letters); to (a folder in GameData, or none); skip (names left out). "there" is what shows that it is installed already: folder:, library: (as the game
loads it) or file: (loose in GameData)."""
import json, os, re, sys, datetime
HERE = os.path.dirname(os.path.abspath(__file__)); SRC = os.path.join(HERE, "..", "..", "src", "Keystone")
facts = {m["id"]: m for m in json.load(open(sys.argv[1], encoding="utf-8"))}
made = sys.argv[2] if len(sys.argv) > 2 else datetime.date.today().isoformat()

# ---- the zips: what each is called here, whose facts it has, what goes in, how it is known to be there
PACKS = {
    "ModuleManager":        ("ModuleManager", [{"file": "ModuleManager*.dll"}], ["library:ModuleManager", "file:ModuleManager*.dll"]),
    "Harmony":              ("Harmony2", [{"find": "000_Harmony"}], ["library:0Harmony", "folder:000_Harmony"]),
    "Shabby":               ("Shabby", [{"find": "Shabby"}], ["library:Shabby", "folder:Shabby"]),
    "ClickThroughBlocker":  ("ClickThroughBlocker", [{"find": "000_ClickThroughBlocker"}], ["library:ClickThroughBlocker", "folder:000_ClickThroughBlocker"]),
    "ToolbarControl":       ("ToolbarController", [{"find": "001_ToolbarControl"}], ["library:ToolbarControl", "folder:001_ToolbarControl"]),
    "PhysicsRangeExtender": ("PhysicsRangeExtender", [{"find": "PhysicsRangeExtender"}], ["folder:PhysicsRangeExtender"]),
    "BDArmory":             ("BDArmoryForRunwayProject", [{"find": "BDArmory"}], ["library:BDArmory", "folder:BDArmory"]),
    "TUFX":                 ("TUFX", [{"find": "TUFX"}], ["library:TUFX", "folder:TUFX"]),
    "Scatterer":            ("Scatterer", [{"find": "Scatterer"}, {"find": "StockScattererConfigs"}], ["library:Scatterer", "folder:Scatterer"]),
    "EVE":                  ("EnvironmentalVisualEnhancements", [{"find": "EnvironmentalVisualEnhancements"}], ["library:EVEManager", "folder:EnvironmentalVisualEnhancements"]),
    "EVE-clouds":           ("EnvironmentalVisualEnhancements-HR", [{"path": "GameData/BoulderCo"}],
                             ["folder:BoulderCo", "folder:AstronomersVisualPack", "folder:Spectra", "folder:StockVisualEnhancements", "folder:StockVolumetricClouds"]),
    "KSPCommunityFixes":    ("KSPCommunityFixes", [{"find": "KSPCommunityFixes"}], ["library:KSPCommunityFixes", "folder:KSPCommunityFixes"]),
    "B9PartSwitch":         ("B9PartSwitch", [{"find": "B9PartSwitch"}], ["library:B9PartSwitch", "folder:B9PartSwitch"]),
    "Waterfall":            ("Waterfall", [{"find": "Waterfall"}], ["library:Waterfall", "folder:Waterfall"]),
    "StockWaterfallEffects": ("StockWaterfallEffects", [{"find": "StockWaterfallEffects"}], ["folder:StockWaterfallEffects"]),
    "Deferred":             ("Deferred", [{"find": "zzz_Deferred"}], ["library:Deferred", "folder:zzz_Deferred"]),
    "ModularFlightIntegrator": ("ModularFlightIntegrator", [{"find": "ModularFlightIntegrator"}], ["library:ModularFlightIntegrator", "folder:ModularFlightIntegrator"]),
    "KSPBurst":             ("KSPBurst-Lite", [{"find": "000_KSPBurst"}], ["folder:000_KSPBurst"]),
    "FAR":                  ("FerramAerospaceResearchContinued", [{"path": "GameData/FerramAerospaceResearch"}], ["library:FerramAerospaceResearch", "folder:FerramAerospaceResearch"]),
    "FireflyAPI":           ("FireflyAPI", [{"find": "FireflyAPI"}], ["library:FireflyAPI", "folder:FireflyAPI"]),
    "Firefly":              ("Firefly", [{"find": "Firefly"}], ["library:Firefly", "folder:Firefly"]),
    "CommunityResourcePack": ("CommunityResourcePack", [{"find": "CommunityResourcePack"}], ["folder:CommunityResourcePack"]),
    "DynamicBatteryStorage": ("DynamicBatteryStorage", [{"path": "GameData/DynamicBatteryStorage"}], ["library:DynamicBatteryStorage", "folder:DynamicBatteryStorage"]),
    "DeployableEngines":    ("DeployableEngines", [{"find": "DeployableEngines"}], ["library:DeployableEngines", "folder:DeployableEngines"]),
    "CryoTanks":            ("CryoTanks", [{"find": "CryoTanks"}], ["folder:CryoTanks"]),
    "CryoEngines":          ("CryoEngines", [{"find": "CryoEngines"}], ["folder:CryoEngines"]),
    "RealBattery":          ("RealBattery", [{"path": "GameData/RealBattery"}, {"path": "GameData/RealBatteryExpansion"}], ["library:RealBattery", "folder:RealBattery"]),
}
# ---- the mods, the strongest first: CKAN's name, the name shown, its makers, which of ours, what it adds, its zips with all it needs, and what to mind
MODS = [
    dict(id="BDArmoryForRunwayProject", name="BD Armory Plus", by="BahamutoD, DocNappers and others", page="https://github.com/BrettRyland/BDArmory",
         goes=["VolumetricExplosions", "Fragmentation", "NaturalOcean"], packs=["ModuleManager", "PhysicsRangeExtender", "BDArmory"],
         adds="Guns and missiles that use our explosions"),
    dict(id="TUFX", name="TUFX", by="shadowmage45, JonnyOThan", page="https://github.com/KSPModStewards/TUFX",
         goes=["NaturalLight", "ImpactFrames", "CineCamera"], packs=["ModuleManager", "Harmony", "Shabby", "ClickThroughBlocker", "ToolbarControl", "TUFX"],
         adds="Turns on Natural Light's film look",
         minds=[dict(mod="VolumetricExplosions", before="0.14.4", say="Update Volumetric Explosions first")]),
    dict(id="Harmony2", name="Harmony", by="Andreas Pardeike, gotmachine", page="https://github.com/KSPModdingLibs/HarmonyKSP",
         goes=["SmoothRunning", "NaturalWeather", "WarmStart", "Keystone"], packs=["Harmony"],
         adds="Needed by Smooth Running"),
    dict(id="Scatterer", name="Scatterer", by="blackrack", page="https://github.com/LGhassen/Scatterer",
         goes=["NaturalOcean", "NaturalWeather", "NaturalLight"], packs=["Scatterer"],
         adds="Better sky and sunsets",
         unless=[dict(there=["folder:RealismOverhaul", "folder:RSSVE", "folder:GPP", "folder:JNSQ", "folder:AstronomersVisualPack", "folder:Spectra"], say="Get it through your planet pack")]),
    dict(id="EnvironmentalVisualEnhancements", name="Environmental Visual Enhancements", by="rbray89, WazWaz, R-T-B, blackrack", page="https://github.com/LGhassen/EnvironmentalVisualEnhancements",
         goes=["FarGround", "NaturalWeather"], packs=["EVE", "EVE-clouds"], main="EVE",
         adds="City lights, and clouds on other planets"),
    dict(id="KSPCommunityFixes", name="KSP Community Fixes", by="Gotmachine and others", page="https://github.com/KSPModdingLibs/KSPCommunityFixes",
         goes=["WarmStart", "SmoothRunning"], packs=["ModuleManager", "Harmony", "KSPCommunityFixes"],
         adds="Fixes many KSP bugs"),
    dict(id="StockWaterfallEffects", name="Stock Waterfall Effects", by="KnightofStJohn", page="https://github.com/KnightofStJohn/StockWaterfallEffects",
         goes=["EngineFlames"], packs=["ModuleManager", "B9PartSwitch", "Waterfall", "StockWaterfallEffects"],
         adds="Better jet and ion engine flames",
         unless=[dict(there=["folder:WaterfallRestock", "folder:RealismOverhaul"], say="Your Waterfall mods already do this")]),
    dict(id="Deferred", name="Deferred", by="blackrack", page="https://github.com/LGhassen/Deferred",
         goes=["NaturalLight", "NaturalWeather"], packs=["Harmony", "Shabby", "Deferred"],
         adds="Better lighting",
         minds=[dict(mod="NaturalLight", before="0.15.1", say="Update Natural Light first"),
                dict(mod="NaturalWeather", before="0.8.1", say="Update Natural Weather first")]),
    dict(id="FerramAerospaceResearchContinued", name="Ferram Aerospace Research", by="ferram4, JonnyOThan, chambem42", page="https://github.com/KSPModStewards/Ferram-Aerospace-Research",
         goes=["NaturalWeather"], packs=["ModuleManager", "Harmony", "ModularFlightIntegrator", "KSPBurst", "KSPCommunityFixes", "FAR"],
         adds="Realistic aerodynamics",
         minds=[dict(say="Changes how craft fly")]),
    dict(id="ParallaxContinued", name="Parallax Continued", by="Linx", page="https://github.com/Gameslinx/Parallax-Continued",
         goes=["VolumetricExplosions", "Fragmentation"], packs=[], there=["library:Parallax", "folder:ParallaxContinued"],
         adds="Grass, trees and rocks",
         big="3.5 GB, get it from its page or CKAN"),
    dict(id="Firefly", name="Firefly", by="MirageDev", page="https://github.com/M1rageDev/Firefly",
         goes=["EngineFlames"], packs=["ModuleManager", "FireflyAPI", "Firefly"],
         adds="Better re-entry effects"),
    dict(id="CryoEngines", name="Cryogenic Engines", by="Nertea", page="https://github.com/post-kerbin-mining-corporation/CryoEngines",
         goes=["EngineFlames", "RocketSmoke"], packs=["ModuleManager", "B9PartSwitch", "CommunityResourcePack", "DynamicBatteryStorage", "DeployableEngines", "CryoTanks", "CryoEngines"],
         adds="Hydrogen and methane engines"),
    dict(id="RealBattery", name="RealBattery", by="Blackliner, Rjoande", page="https://github.com/Rjoande/RealBattery",
         goes=["VolumetricExplosions"], packs=["ModuleManager", "B9PartSwitch", "CommunityResourcePack", "RealBattery"],
         adds="Realistic batteries",
         minds=[dict(say="Changes how batteries work")]),
]
def tidy(v): return re.sub(r"^\d+:", "", v).lstrip("v").replace("release-", "")
packs = {}
for name, (fact, put, there) in PACKS.items():
    m = facts[fact]
    assert m["download"].startswith("https://github.com/") and "/releases/download/" in m["download"], m["download"]
    assert re.fullmatch(r"[0-9A-Fa-f]{64}", m["sha256"]) and m["size"] > 1000, name
    packs[name] = dict(name=m["name"].replace("BDArmory Plus", "BD Armory Plus"), version=tidy(m["version"]), zip=m["download"], bytes=m["size"], sha256=m["sha256"].lower(), put=put, there=there)
for m in MODS:
    for p in m["packs"]: assert p in packs, p
    if m["packs"]:
        main = packs[m.pop("main", m["packs"][-1])]
        m["version"] = main["version"]; m.setdefault("there", main["there"])
    m["licence"] = facts[m["id"]]["licence"].replace("restricted", "all rights reserved")
used = {p for m in MODS for p in m["packs"]}
data = dict(form=1, made=made, packs={k: v for k, v in packs.items() if k in used}, mods=MODS)
text = json.dumps(data, ensure_ascii=False, indent=1) + "\n"
def write(name, words):
    path = os.path.join(SRC, name); temp = path + ".new"
    with open(temp, "w", encoding="utf-8", newline="\n") as f: f.write(words)
    os.replace(temp, path)
write("friends.json", text)
small = json.dumps(data, ensure_ascii=False, separators=(",", ":"))
write("FriendsList.cs", "namespace Keystone\n{\n    public static partial class Friends\n    {\n        // (written by tools/friends/make.py, as is friends.json beside it: the same list, inside the library)\n        const string Built = @\""
      + small.replace('"', '""') + "\";\n    }\n}\n")
print(len(MODS), "mods,", len(data["packs"]), "zips;", len(small), "letters; made", made)
