using System;
using System.Globalization;

namespace SmartGarden.Util
{
    // Estimated lux from the 4-pin LDR module's AO (light_raw, ESP32 12-bit ADC). ADR-012.
    // Display only: never fed into health or alerts, because the module saturates near 1 100 lux.
    //   1. Divider, LDR on the GND side (brighter = lower ADC): R_ldr = R_FIXED * raw / (4095 - raw)
    //   2. LDR law, GL5528 datasheet: R = R10 * (lux / 10)^(-GAMMA)  =>  lux = 10 * (R10 / R_ldr)^(1 / GAMMA)
    // Only raw in [MinRaw, MaxRaw] (≈150–2450 mV, Espressif's 11 dB window) is converted; outside it the
    // reading is shown as a bound. Accuracy is a factor of ~3 either way (R10 spread 8–20 kΩ).
    public static class LightEstimate
    {
        public const double FixedOhms = 10000;   // module's on-board resistor ("103")
        public const double R10Ohms = 12600;     // geometric mean of GL5528's 8–20 kΩ at 10 lux
        public const double Gamma = 0.7;         // GL5528 datasheet
        public const int MinRaw = 186;           // 150 mV of 3.3 V
        public const int MaxRaw = 3040;          // 2450 mV of 3.3 V

        public static double Lux(int raw)
        {
            if (raw <= 0 || raw >= 4095) throw new ArgumentOutOfRangeException(nameof(raw));
            double ldr = FixedOhms * raw / (4095.0 - raw);
            return 10 * Math.Pow(R10Ohms / ldr, 1 / Gamma);
        }

        // "≈ 190 lux", "> 1,100 lux" (too bright for this module), "< 3 lux" (dark).
        public static string Format(int raw)
        {
            if (raw < MinRaw) return "> " + Round(Lux(MinRaw)) + " lux";
            if (raw > MaxRaw) return "< " + Round(Lux(MaxRaw)) + " lux";
            return "≈ " + Round(Lux(raw)) + " lux";
        }

        // Two significant figures: the estimate is not more precise than that.
        static string Round(double lux)
        {
            if (lux < 10) return Math.Round(lux).ToString("0", CultureInfo.InvariantCulture);
            double step = Math.Pow(10, Math.Floor(Math.Log10(lux)) - 1);
            return (Math.Round(lux / step) * step).ToString("#,0", CultureInfo.InvariantCulture);
        }
    }
}
