using System;
using CityGame.Core.EditorTools;
using CityGame.Life.EditorTools;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CityGame.Town.EditorTools
{
    /// <summary>The whole city in the editor with a town whose players and clock the test makes up.</summary>
    public sealed class TownRig : IDisposable
    {
        public const float Step = 1f / 15f;
        public readonly LifeRig rig = new LifeRig();
        public double clock = 1000d;
        private GameObject all;

        public TownWorld Town => rig.life.Town;

        public static TownRig Make()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion == null)
            {
                SelfTests.Check(false, "town: the scene has a CityExpansion");
                return null;
            }
            if (expansion.Generated == null)
            {
                expansion.Build(true);
            }
            TownRig made = new TownRig { all = IslandWorld.BuildAll(null) };
            Physics.SyncTransforms();
            made.Town.Clock = () => made.clock;
            made.rig.life.Clock = () => made.clock;
            made.Town.LookForMovers = list => { };
            return made;
        }

        public static TownWatcher Eye(ulong client, Vector3 at, float yaw, float aspect)
        {
            return new TownWatcher { client = client, at = at, yaw = yaw, fov = 70f, aspect = aspect, far = 600f, eye = 1.65f };
        }

        public void Dispose()
        {
            Town.Clear();
            IslandWorld.Free(all);
            Physics.SyncTransforms();
        }
    }
}
