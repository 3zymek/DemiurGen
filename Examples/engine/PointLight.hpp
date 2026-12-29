#pragma once
#include "Annotations.hpp"
#include "../generated/PointLight.generated.hpp"

namespace lum {
LUM_CLASS(DisplayName = "Point Light", SerializationName = "point_light", Category = "Lighting")
struct PointLight {
    LUM_GENERATED_BODY()

    LUM_PROPERTY(MinVal = 0.0, MaxVal = 1.0)
    float mIntensity = 1.0f;

    LUM_PROPERTY(DisplayName = "Range")
    float mRadius = 10.0f;

    LUM_FUNCTION()
    float GetIntensity() const;
};
}


