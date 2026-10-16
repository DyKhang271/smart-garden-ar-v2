#pragma once
#include <array>
#include <algorithm>
#include <cmath>
namespace garden {
inline float soilPercent(float raw, int dry, int wet) {
    if (dry <= wet || dry > 4095 || wet < 0 || !std::isfinite(raw) || raw < 0 || raw > 4095) return NAN;
    return std::max(0.0f, std::min(100.0f, (dry - raw) * 100.0f / (dry - wet)));
}
inline float trimmedSoil(const std::array<int, 16>& samples) {
    int sum = 0, low = 4095, high = 0;
    for (int raw : samples) {
        if (raw < 0 || raw > 4095) return NAN;
        sum += raw; low = std::min(low, raw); high = std::max(high, raw);
    }
    return float(sum - low - high) / 14;
}
}
