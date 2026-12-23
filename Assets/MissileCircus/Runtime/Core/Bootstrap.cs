using System;
using UnityEngine;

namespace MissileCircus
{
    /// The only object in the scene. Everything else is made in code.
    public sealed class Bootstrap : MonoBehaviour
    {
        public CircusAssets assets;
        void Start() { Application.runInBackground = true; var args = AppArgs.Parse(Application.isEditor ? Array.Empty<string>() : Environment.GetCommandLineArgs()); gameObject.AddComponent<CircusApp>().Init(assets, args); }
    }
}
