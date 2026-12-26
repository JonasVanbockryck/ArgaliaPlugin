using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppSystem.Collections.Generic;
using UnityEngine;
using UnityEngine.ProBuilder;


namespace ArgaliaPlugin;

[BepInPlugin(GUID, NAME, VERSION)]
[BepInDependency("Lethe", (BepInDependency.DependencyFlags)1)]
public class Main : BasePlugin
{
    public const string GUID = $"{AUTHOR}.{NAME}";
    public const string NAME = "xArgaliaPlugin";
    public const string VERSION = "1.0.0";
    public const string AUTHOR = "TheFroggo";

    public override void Load()
    {
        Harmony harmony = new Harmony("xArgaliaPlugin");
        ArgaliaPassive.Setup(harmony);
    }
}
