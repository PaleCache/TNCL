using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        const float TrickTime = 1.2f, TrickLaunch = 9f;
        Transform trickSled;
        Vector3 trickSpin;
        float trickUntil;
        Rigidbody[] trickBodies;

        void Backflip() => StartTrick(sled => -sled.right);
        void Frontflip() => StartTrick(sled => sled.right);
        void BarrelRoll() => StartTrick(sled => sled.forward);

        void StartTrick(System.Func<Transform, Vector3> axis)
        {
            if (noClip || trickSled != null) return;
            var sled = FindSled();
            if (sled == null) return;
            trickSled = sled;
            trickBodies = SledBodies();
            trickSpin = axis(sled).normalized * (2f * Mathf.PI / TrickTime);
            trickUntil = Time.fixedTime + TrickTime;
            levelUntil = 0f; 
            foreach (var body in trickBodies)
                body.AddForce(Vector3.up * TrickLaunch, ForceMode.VelocityChange);
        }

       
        void TrickStep()
        {
            if (trickSled == null) return;
            var bodies = System.Array.FindAll(trickBodies, b => b != null && !b.isKinematic);
            float mass = 0f;
            Vector3 centre = Vector3.zero, velocity = Vector3.zero;
            foreach (var body in bodies)
            {
                mass += body.mass;
                centre += body.worldCenterOfMass * body.mass;
                velocity += body.velocity * body.mass;
            }
            bool done = noClip || Time.fixedTime >= trickUntil;
            if (mass > 0f)
            {
                centre /= mass;
                velocity /= mass;
                var spin = done ? Vector3.zero : trickSpin;
                foreach (var body in bodies)
                {
                    body.angularVelocity = spin;
                    body.velocity = velocity + Vector3.Cross(spin, body.worldCenterOfMass - centre);
                }
            }
            if (done) trickSled = null;
        }
    }
}
