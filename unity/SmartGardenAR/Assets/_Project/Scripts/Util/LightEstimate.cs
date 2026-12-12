using System;
using SmartGarden.Data;

namespace SmartGarden.Util
{
    // ponytail: only esp32-01 was checked against dark and flashlight samples.
    // Other devices keep raw ADC until they have their own reference measurements.
    public sealed class LightEstimate
    {
        const int Dim = 3600, Bright = 1900, Hysteresis = 200;
        string plantId;
        DateTimeOffset? bound;
        DateTimeOffset last;
        int previous, newest, count;
        string level;
        Alert warning;

        public void Forget(string id)
        {
            if (plantId != id) return;
            plantId = null;
            count = 0;
            warning = null;
            level = null;
        }

        bool Matches(PlantSummary p) => p != null && p.DeviceId == "esp32-01" && p.Id == plantId && p.DeviceBoundAt == bound;

        public void Observe(PlantSummary p)
        {
            var sample = p.Latest;
            if (p.DeviceId != "esp32-01" || !p.DeviceOnline || sample?.Light != null ||
                sample?.LightRaw is not int raw || raw < 0 || raw > 4095)
            {
                Forget(p.Id);
                return;
            }

            if (!Matches(p) || (sample.Time - last).TotalSeconds > 20)
            {
                Forget(plantId);
                plantId = p.Id;
                bound = p.DeviceBoundAt;
            }
            if (count > 0 && sample.Time <= last) return;
            last = sample.Time;
            if (count >= 2)
            {
                int low = Math.Min(raw, Math.Min(previous, newest)), high = Math.Max(raw, Math.Max(previous, newest));
                int median = raw + previous + newest - low - high;
                bool dim = median >= Dim || level == "Yếu" && median >= Dim - Hysteresis;
                bool bright = median <= Bright || level == "Mạnh" && median <= Bright + Hysteresis;
                level = dim ? "Yếu" : bright ? "Mạnh" : "Vừa";
                string kind = dim ? "low_light" : bright ? "high_light" : null;
                if (kind == null || warning?.Kind != kind) warning = null;
                if (kind != null && warning == null && Day(last) &&
                    (dim ? low >= Dim : high <= Bright))
                {
                    warning = new Alert { PlantId = p.Id, CreatedAt = last, Kind = kind,
                        Message = dim ? "Ánh sáng yếu. Kiểm tra xem cây có đủ 6 giờ nắng mỗi ngày."
                            : "Ánh sáng mạnh. Nếu nắng gắt, giữ lá che quả hoặc che lưới." };
                }
            }
            previous = newest;
            newest = raw;
            count = Math.Min(3, count + 1);
        }

        static bool Day(DateTimeOffset time) => AlertRules.InWindow("day", time.ToOffset(TimeSpan.FromHours(7)).Hour);

        public string Display(PlantSummary p) => Matches(p) ? level ?? "Đang đo" : TimeFmt.LightMetric(p?.Latest);

        public Alert Warning(PlantSummary p, DateTimeOffset now) =>
            Matches(p) && p.DeviceOnline && Day(now) && (now - last).TotalSeconds is >= -5 and <= 30 ? warning : null;
    }
}
