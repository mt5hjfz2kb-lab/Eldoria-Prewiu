using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Eldoria.Application;
using Eldoria.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    // Installed only in a disposable copy of Main's Play Mode test assembly.
    public sealed class RegionParityObservation
    {
        [UnityTest]
        public IEnumerator RecordRuntimeGeography()
        {
            string output = Environment.GetEnvironmentVariable("VALORIA_QA_REGION_PARITY");
            Assert.That(output, Is.Not.Null.And.Not.Empty);
            Assert.That(Environment.GetEnvironmentVariable("VALORIA_GAMEPLAY_PROBE"), Is.EqualTo("1"));
            MonoBehaviour host = null;
            GameObject world = null;
            Action<MonoBehaviour, GameObject, Component, Camera> ready = (h, w, n, c) => { host = h; world = w; };
            // Reuse the unchanged scene bootstrap of the pinned case, including its readiness checks.
            var boot = typeof(RegionOneCanonIntegratedAcceptanceTests).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(boot);
            yield return (IEnumerator)boot.Invoke(null, new object[] { ready });
            var placement = world.GetComponentsInChildren<MonoBehaviour>(true)
                .Single(x => x && x.GetType().Name == "RegionOneResourcePlacement");
            var routes = (IWorldMarchRoutes)placement.GetType().GetProperty("MarchRoutes").GetValue(placement);
            var city = host.GetType().GetProperty("City").GetValue(host);
            Assert.That((bool)city.GetType().GetProperty("Probe").GetValue(city), Is.True);
            var snapshot = ((LocalGateway)city.GetType().GetProperty("Gateway").GetValue(city)).Snapshot();
            var field = routes.GetType().GetField("cells", BindingFlags.Instance | BindingFlags.NonPublic);
            var cells = (Dictionary<Vector2Int, Vector3>)field.GetValue(routes);
            Assert.That(cells.Count, Is.GreaterThan(0));
            Directory.CreateDirectory(output);
            using (var grid = new BinaryWriter(new FileStream(Path.Combine(output, "grid.bin"), FileMode.CreateNew)))
                foreach (var cell in cells.OrderBy(c => c.Key.y).ThenBy(c => c.Key.x))
                {
                    grid.Write(cell.Key.x); grid.Write(cell.Key.y);
                    grid.Write(cell.Value.x); grid.Write(cell.Value.y); grid.Write(cell.Value.z);
                }
            var targets = world.GetComponentsInChildren<WorldHotspot>(true).Where(t => !string.IsNullOrEmpty(t.Id))
                .Select(t => t.Id).Concat(snapshot.WorldResourceLocations.Select(t => t.TargetId))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.That(targets, Does.Contain("forest-valoria"));
            Assert.That(targets, Does.Contain("quarry-valoria"));
            Assert.That(targets, Does.Contain("corrupt-scout"));
            using (var record = new BinaryWriter(new FileStream(Path.Combine(output, "routes.bin"), FileMode.CreateNew)))
                foreach (var id in targets)
                {
                    bool reachable = routes.TryRoute(snapshot, id, out var points);
                    if (id == "forest-valoria" || id == "quarry-valoria" || id == "corrupt-scout")
                        Assert.That(reachable, Is.True, id);
                    record.Write(id);
                    record.Write(reachable);
                    if (!reachable) continue;
                    record.Write(points.Count);
                    foreach (var p in points) { record.Write(p.X); record.Write(p.Y); record.Write(p.Z); }
                }
        }
    }
}
