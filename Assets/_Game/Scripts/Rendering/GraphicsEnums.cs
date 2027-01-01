using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.Rendering
{
    public enum GraphicsQualityTier
    {
        Performance = 0,
        High = 1,
        Ultra = 2
    }

    public enum MotionBlurLevel
    {
        Off = 0,
        Low = 1,
        High = 2
    }
}
