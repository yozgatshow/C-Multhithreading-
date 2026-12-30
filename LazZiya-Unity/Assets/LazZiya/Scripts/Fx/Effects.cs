using System.Collections.Generic;
using UnityEngine;

namespace LazZiya
{
    /// <summary>All visual effects in one place.</summary>
    public sealed class Effects
    {
        public readonly ParticleField Particles;
        public readonly GunEffects Guns;
        public readonly RainField Rain;
        public readonly BeaconPool Beacons;
        public readonly ContactShadows Shadows;
        public readonly Headlight Headlight;

        public Effects(Transform parent, int noReflectLayer)
        {
            var root = new GameObject("Efektler").transform;
            root.SetParent(parent, false);
            Particles = new ParticleField(root, noReflectLayer);
            Guns = new GunEffects(root, noReflectLayer, Particles);
            Rain = new RainField(root, noReflectLayer);
            Beacons = new BeaconPool(root, noReflectLayer);
            Shadows = new ContactShadows(noReflectLayer);
            Headlight = new Headlight(root);
        }

        public void Puff(float x, float y, float z, in Puff puff) => Particles.Emit(new Vector3(x, y, z), puff);

        public void Puff(Vector3 pos, in Puff puff) => Particles.Emit(pos, puff);

        public void Update(float dt, Vector3 eye)
        {
            Particles.Update(dt);
            Guns.Update(dt, eye);
        }

        public void UpdateShadows(List<Human> humans, List<Car> cars) => Shadows.Update(humans, cars);
    }
}
