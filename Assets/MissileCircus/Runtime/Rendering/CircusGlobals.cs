using UnityEngine;

namespace MissileCircus
{
    /// CPU mirror of the MCGlobals constant buffer in Shaders/Circus.hlsl. Field order is the layout.
    public unsafe struct CircusGlobals
    {
        public const int MaxLights = 24;
        public Vector4 camPos, time, sunDir, sunRad, sunLocal, atmo, cloudA, cloudB, cloudC, ambTop, cloudRes, smokeRes, screen, focus, smokeP, celP;
        public Matrix4x4 cloudVol, smokeVol;
        public Vector4 volP;
        public fixed float lightPos[MaxLights * 4];
        public fixed float lightCol[MaxLights * 4];
    }

    /// One transient light of the show (explosion, flare, engine). Evaluated from the timeline, never accumulated.
    public struct ShowLight { public Vector3 position; public float radius; public Vector3 color; public float weight; }
}
