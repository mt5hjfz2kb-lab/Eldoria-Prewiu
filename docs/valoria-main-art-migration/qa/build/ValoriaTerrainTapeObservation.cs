using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Eldoria.Tests
{
    public sealed class ValoriaTerrainTapeObservation
    {
        [UnityTest]
        public IEnumerator ObserveTerrain()
        {
            yield return new RegionParityObservation().RecordRuntimeGeography();
            if (Environment.GetEnvironmentVariable("ELDORIA_BAKE_TERRAIN_QUERIES") != "1")
                yield break;

            var placement = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(component => component && component.GetType().FullName == "Eldoria.World4XCanon.RegionOneResourcePlacement");
            var capture = placement.GetType().GetProperty("CapturedTerrainQueries", BindingFlags.Public | BindingFlags.Static);
            Assert.NotNull(capture);
            var tape = (byte[])capture.GetValue(null);
            Assert.That(tape, Is.Not.Null.And.Not.Empty);
            var output = Path.Combine(Environment.GetEnvironmentVariable("VALORIA_QA_REGION_PARITY"), "terrain.bytes");
            using (var stream = new FileStream(output, FileMode.CreateNew))
                stream.Write(tape, 0, tape.Length);
        }
    }
}
