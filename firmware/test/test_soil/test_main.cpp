#include <unity.h>
#include "SoilConverter.h"
void setUp() {}
void tearDown() {}
void endpoints_clamp_and_midpoint() {
    TEST_ASSERT_FLOAT_WITHIN(0.001, 0, garden::soilPercent(3000, 3000, 1300));
    TEST_ASSERT_FLOAT_WITHIN(0.001, 100, garden::soilPercent(1300, 3000, 1300));
    TEST_ASSERT_FLOAT_WITHIN(0.001, 50, garden::soilPercent(2150, 3000, 1300));
    TEST_ASSERT_FLOAT_WITHIN(0.001, 100, garden::soilPercent(100, 3000, 1300));
    TEST_ASSERT_FLOAT_WITHIN(0.001, 0, garden::soilPercent(4095, 3000, 1300));
}
void invalid_calibration_and_samples() {
    for (float raw : {float(NAN), float(INFINITY), -1.0f, 4096.0f})
        TEST_ASSERT_TRUE(std::isnan(garden::soilPercent(raw, 3000, 1300)));
    TEST_ASSERT_TRUE(std::isnan(garden::soilPercent(2000, 1000, 1000)));
    TEST_ASSERT_TRUE(std::isnan(garden::soilPercent(2000, 1000, 3000)));
    TEST_ASSERT_TRUE(std::isnan(garden::soilPercent(2000, 5000, 1000)));
    TEST_ASSERT_TRUE(std::isnan(garden::soilPercent(2000, 3000, -1)));
}
void trimmed_sixteen_rejects_extremes() {
    std::array<int, 16> s; s.fill(2000); s[0] = 0; s[1] = 4095;
    TEST_ASSERT_FLOAT_WITHIN(0.001, 2000, garden::trimmedSoil(s));
    s[0] = -1; TEST_ASSERT_TRUE(std::isnan(garden::trimmedSoil(s)));
}
int main() { UNITY_BEGIN(); RUN_TEST(endpoints_clamp_and_midpoint); RUN_TEST(invalid_calibration_and_samples); RUN_TEST(trimmed_sixteen_rejects_extremes); return UNITY_END(); }
