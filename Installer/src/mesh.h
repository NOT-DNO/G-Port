// Small maths
#pragma once
#include <cmath>
#include <cstdint>
#include <vector>
#include <algorithm>

const float PI = 3.14159265f;
struct V4 { float x = 0, y = 0, z = 0, w = 0; };
inline float clamp01(float x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
inline float mix(float a, float b, float k) { return a + (b - a) * k; }
inline float smooth(float a, float b, float x) { x = clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
