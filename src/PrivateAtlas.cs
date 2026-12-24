using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Silksong.UnityHelper.Util;
using UnityEngine;

namespace KnightCrest;

internal static class PrivateAtlas
{
    const string Prefix="KnightCrest_Private_";
    [ThreadStatic] static bool building;

    // Patchwork scans all tk2d collections at init and reload. Generated
    // materials can contain shader paths and are not skin files.
    internal static void Install(Harmony patches,ManualLogSource log)
    {
        if(!Chainloader.PluginInfos.TryGetValue("Patchwork",out var plugin) || !plugin.Instance)return;
        try
        {
            var loader=plugin.Instance.GetType().Assembly.GetType("Patchwork.Handlers.SpriteLoader");
            var method=loader?.GetMethod("LoadCollection",new[]{typeof(tk2dSpriteCollectionData)});
            if(method==null){log.LogWarning("KC Patchwork loader not recognized");return;}
            patches.Patch(method,prefix:new HarmonyMethod(typeof(PrivateAtlas),nameof(AllowSkin)));
            log.LogInfo("KC private atlas guard active for Patchwork");
        }
        catch(Exception e){log.LogWarning("KC Patchwork adapter unavailable: "+e.Message);}
    }

    static bool AllowSkin(tk2dSpriteCollectionData __0)
    {
        if(!__0)return true;
        return !(building && __0.name=="SpriteCollection") &&
            !__0.name.StartsWith(Prefix,StringComparison.Ordinal);
    }

    internal static tk2dSpriteCollectionData Create(string key,IEnumerable<Texture2D> sprites,
        IEnumerable<Vector2> spriteCenters,float pixelsPerUnit)
    {
        bool previous=building;
        building=true;
        try
        {
            var data=Tk2dUtil.CreateTk2dSpriteCollection(sprites:sprites,spriteCenters:spriteCenters,pixelsPerUnit:pixelsPerUnit);
            data.name=Prefix+key;
            for(int i=0;i<data.materials.Length;i++)
                if(data.materials[i])data.materials[i].name=Prefix+key+"_"+i;
            return data;
        }
        finally {building=previous;}
    }
}
