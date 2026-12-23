using System;

namespace MissileCircus
{
    /// Written by Editor/Build at every build and embedded in the player. Describes the build machine only.
    [Serializable]
    public sealed class BuildInfo
    {
        public string version = "N/A", buildTimeUtc = "N/A", commit = "N/A", configuration = "Editor", platform = "N/A";
        public string unityVersion = "N/A", hdrpVersion = "N/A", unityCliVersion = "N/A", scriptingBackend = "N/A", graphicsApis = "N/A", colorSpace = "N/A";
    }
}
