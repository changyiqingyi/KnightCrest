using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Silksong.UnityHelper.Util;
using UnityEngine;

namespace KnightCrest;

internal static class PrivateAtlas
{
    const string Prefix="KnightCrest_Private_";
    const string T2DOnly="com.yourname.customizer.t2donly";
    [ThreadStatic] static bool building;
    static ManualLogSource? guardLog;
    static bool guardChecked;

    // CustomizerT2DOnly hooks Material setters in OnEnable(), but builds its
    // _keys/_map lookup in Start(). If its skin folder is absent, Start() bails
    // out and leaves _keys null forever, so TrySwap throws on any material
    // assignment. Supply an empty lookup once when the field is still null;
    // a healthy CustomizerT2DOnly overwrites it with its real keys in Start().
    static void GuardCustomizerT2D()
    {
        if(guardChecked)return;
        guardChecked=true;
        if(!Chainloader.PluginInfos.TryGetValue(T2DOnly,out var info) || !info.Instance)return;
        try
        {
            var field=info.Instance.GetType().GetField("_keys",BindingFlags.Instance|BindingFlags.NonPublic);
            if(field!=null && field.GetValue(info.Instance)==null)
            {
                field.SetValue(info.Instance,new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                guardLog?.LogInfo("KC CustomizerT2DOnly empty lookup guard applied");
            }
        }
        catch(Exception e){guardLog?.LogWarning("KC CustomizerT2DOnly lookup guard unavailable: "+e.Message);}
    }

    // Patchwork scans all tk2d collections at init and reload. Generated
    // materials can contain shader paths and are not skin files.
    internal static void Install(Harmony patches,ManualLogSource log)
    {
        guardLog=log;
        GuardCustomizerT2D();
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
        GuardCustomizerT2D();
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
