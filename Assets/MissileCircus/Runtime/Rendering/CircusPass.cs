using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace MissileCircus
{
    /// Bridges HDRP's frame to the world renderer.
    [Serializable]
    public sealed class CircusPass : CustomPass
    {
        [NonSerialized] public DemoWorld world;
        protected override bool executeInSceneView => false;
        protected override void Execute(CustomPassContext ctx) { world?.RenderMedium(ctx); }
    }
}
