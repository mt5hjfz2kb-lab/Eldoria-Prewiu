#if UNITY_EDITOR
using System;
using System.IO;
using Eldoria.Application;
using Eldoria.Domain;
using Eldoria.Infrastructure;
using UnityEditor;
using UnityEngine;

public static class HistoricalSaveRoundtrip
{
    sealed class Clock : IClock
    {
        public long UtcTicks => new DateTime(2026,10,16,12,0,0,DateTimeKind.Utc).Ticks;
    }

    public static void Run()
    {
        try
        {
            var output = Environment.GetEnvironmentVariable("VALORIA_QA_HISTORICAL");
            var root = Directory.GetParent(UnityEngine.Application.dataPath).Parent.FullName;
            foreach (string version in new[]{"v2","v3"})
            {
                string fixture = Path.Combine(root,"docs/evidence/valoria-layered-construction-20261016",
                    "playable-entry-"+version,"complete-playerstate-before-reset.json");
                var folder = Path.Combine(output,version);
                Directory.CreateDirectory(folder);
                var copy = Path.Combine(folder,"disposable.json");
                File.Copy(fixture,copy,false);
                var store = new FileStateStore(copy);
                var old = store.Load();
                if (old == null || old.SchemaVersion!=1 || string.IsNullOrEmpty(old.PlayerId))
                    throw new InvalidDataException("Historical file could not be read using Main's FileStateStore.");
                var clock=new Clock();
                var first=new LocalGateway(clock,store).Snapshot();
                if (first.PlayerId!=old.PlayerId || first.BastionLevel!=old.BastionLevel)
                    throw new InvalidDataException("Player identity or Bastion no longer matches the historical save.");
                var before=JsonUtility.ToJson(first,true);
                File.WriteAllText(Path.Combine(folder,"hydrated.json"),before);
                store.Save(first);
                var reopened=JsonUtility.ToJson(new LocalGateway(clock,new FileStateStore(copy)).Snapshot(),true);
                File.WriteAllText(Path.Combine(folder,"reopened.json"),reopened);
                if (before!=reopened) throw new InvalidDataException("State differs after reopening "+version);
            }
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
#endif
