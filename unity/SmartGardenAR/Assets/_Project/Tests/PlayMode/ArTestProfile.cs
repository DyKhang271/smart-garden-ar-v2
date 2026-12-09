using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SmartGarden.Data;
using SmartGarden.State;
using SmartGarden.UI;

namespace SmartGarden.PlayModeTests
{
    // Explicit cached profile/identity for synthetic tests. Production has no seed fallback.
    internal static class ArTestProfile
    {
        internal static void Bind(ArGardenRuntime runtime, string id, int index = 0, string marker = "pot-01")
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(ArGardenRuntime);
            var store = (GardenStore)type.GetField("store", flags).GetValue(runtime);
            if (store.Plant(id) == null)
            {
                var list = store.Plants.ToList(); list.Add(new PlantSummary { Id = id, MarkerId = marker, Name = "Cây đã đồng bộ", Health = new Health { State = "unknown" } }); store.ReplacePlants(list);
            }
            ((string[])type.GetField("slotPlantIds", flags).GetValue(runtime))[index] = id;
            ((string[])type.GetField("slotMarkerIds", flags).GetValue(runtime))[index] = marker;
            type.GetField("captureGeneration", flags).SetValue(runtime, ((int[])type.GetField("slotGenerations", flags).GetValue(runtime))[index]);
        }
    }
}
