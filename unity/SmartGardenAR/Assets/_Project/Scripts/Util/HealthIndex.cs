using System;
using SmartGarden.Data;

namespace SmartGarden.Util
{
    // Port of backend/app/health_index.py (contract health_vectors.json). Pure; caller decides online.
    public static class HealthIndex
    {
        static readonly TimeSpan Local = TimeSpan.FromHours(7); // Asia/Ho_Chi_Minh has no DST.
        static readonly (string Name, Func<SensorValues, float?> Value, float Lo, float Hi, float Margin, float Weight)[] Tomato =
        {
            ("soil", v => v?.Soil, 40, 70, 20, .5f),
            ("temp", v => v?.Temperature, 18, 30, 8, .3f),
            ("light", v => v?.Light, 5000, 50000, 4000, .2f),
        };

        public static double Score(double value, double lo, double hi, double margin) =>
            Math.Max(0, 1 - Math.Max(Math.Max(lo - value, value - hi), 0) / margin);

        public static Health Compute(SensorValues latest, DateTimeOffset now, DiagnosisSummary recentDiagnosis, bool online)
        {
            int hour = now.ToOffset(Local).Hour;
            bool day = hour >= 6 && hour < 18;
            var components = new HealthComponents();
            double sum = 0, weights = 0;
            foreach (var (name, read, lo, hi, margin, weight) in Tomato)
            {
                float? reading = read(latest);
                float? component = reading.HasValue && (name != "light" || day) ? (float?)Score(reading.Value, lo, hi, margin) : null;
                if (name == "soil") components.Soil = component;
                else if (name == "temp") components.Temperature = component;
                else components.Light = component;
                if (component.HasValue) { sum += component.Value * weight; weights += weight; }
            }
            bool capped = recentDiagnosis != null && !recentDiagnosis.Uncertain && recentDiagnosis.Label != null &&
                          !recentDiagnosis.Label.EndsWith("_healthy", StringComparison.Ordinal) &&
                          (now - recentDiagnosis.CreatedAt).TotalSeconds is var age && age >= 0 && age <= 86400;
            double? value = online && weights > 0 ? Math.Round(sum / weights, 3, MidpointRounding.ToEven) : (double?)null;
            if (value.HasValue && capped) value = Math.Min(value.Value, .6);
            string state = value == null ? "unknown" : value >= .7 ? "healthy" : value >= .4 ? "warning" : "critical";
            return new Health { Value = value.HasValue ? (float?)value.Value : null, State = state, Components = components, DiseaseCapped = capped };
        }
    }
}
