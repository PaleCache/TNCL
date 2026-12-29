using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        const float TrickTime = 1.2f, TrickLaunch = 9f;

        class Move
        {
            public float Time;
            public float Launch;
            public float Beat;
            public Func<float, float> Height;
            public bool SelfRight;
            public float Drive;
            public Func<Transform, float, Vector3> Spin;
        }

        Transform trickSled;
        Move trickMove;
        readonly Queue<Move> nextMoves = new Queue<Move>();
        float trickStart;
        int trickBeat;
        Rigidbody[] trickBodies;
        float[] trickSpinLimits;

        void Backflip() => StartMoves(Flip(sled => -sled.right));
        void Frontflip() => StartMoves(Flip(sled => sled.right));
        void BarrelRoll() => StartMoves(Flip(sled => sled.forward));

        void Spin360() => StartMoves(SpinMove());
        void NodYes() => StartMoves(NodMove());
        void ShakeNo() => StartMoves(ShakeMove());
        void Bow() => StartMoves(BowMove());
        void HappyHops() => StartMoves(HopMove());
        void Shimmy() => StartMoves(ShimmyMove());
        void SideRock() => StartMoves(RockMove());
        void DanceParty() => StartMoves(ShimmyMove(), RockMove(), NodMove(), HopMove(), SpinMove(), BowMove());

        static Move Flip(Func<Transform, Vector3> axis)
        {
            Vector3? fixedSpin = null;
            return new Move
            {
                Time = TrickTime, Launch = TrickLaunch,
                Spin = (sled, t) => (fixedSpin ?? (fixedSpin = axis(sled).normalized * (2f * Mathf.PI / TrickTime))).Value
            };
        }


        static float Wave(float t, float degrees, float perSecond)
        {
            float w = 2f * Mathf.PI * perSecond;
            return degrees * Mathf.Deg2Rad * w * Mathf.Cos(w * t);
        }


        static float AirFor(float seconds) => -Physics.gravity.y * seconds / 2f;

        static Move SpinMove() => new Move
        {
            Time = 1.2f, Launch = AirFor(1.2f),
            Spin = (sled, t) => Vector3.up * (2f * Mathf.PI / 1.2f)
        };

        static Move NodMove() => new Move
        {
            Time = 1.6f, Beat = 0.4f,
            Spin = (sled, t) => sled.right * Wave(t, 18f, 1.25f)
        };

        static Move ShakeMove() => new Move
        {
            Time = 1.6f, Beat = 0.4f,
            Spin = (sled, t) => Vector3.up * Wave(t, 30f, 1.25f)
        };

        static Move BowMove() => new Move
        {
            Time = 1.2f, Launch = AirFor(1.2f),
            Spin = (sled, t) => sled.right * (35f * Mathf.Deg2Rad * Mathf.PI / 1.2f * Mathf.Sin(2f * Mathf.PI * t / 1.2f))
        };

        static Move HopMove() => new Move
        {
            Time = 1.5f, Beat = 0.5f,
            Spin = (sled, t) => sled.right * Wave(t, 8f, 2f)
        };

        static Move ShimmyMove() => new Move
        {
            Time = 1.6f, Beat = 0.4f,
            Spin = (sled, t) => Vector3.up * Wave(t, 15f, 2.5f) + sled.forward * Wave(t, 10f, 2.5f)
        };

        static Move RockMove() => new Move
        {
            Time = 2f, Beat = 0.5f,
            Spin = (sled, t) => sled.forward * Wave(t, 25f, 1f)
        };

        void DoubleBackflip() => StartMoves(DoubleFlipMove());
        void Corkscrew() => StartMoves(CorkscrewMove());
        void Helicopter() => StartMoves(HelicopterMove());
        void VictoryPose() => StartMoves(PoseMove());
        void TailSpin() => StartMoves(TailSpinMove());
        void Moonwalk() => StartMoves(MoonwalkMove());
        void GrandFinale() => StartMoves(MoonwalkMove(), TailSpinMove(), CorkscrewMove(), HelicopterMove(), PoseMove());
        static float Hold(float t, float time) =>
        Mathf.SmoothStep(0f, 1f, Mathf.Min(t, time - t) / (time * 0.25f));
        static Vector3 Turn(Vector3 axis, Func<float, float> degrees, float t) =>
        axis * ((degrees(t + Time.fixedDeltaTime) - degrees(t)) * Mathf.Deg2Rad / Time.fixedDeltaTime);

        static Move DoubleFlipMove() => new Move
        {
            Time = 2.4f, Height = t => 5f * Hold(t, 2.4f), SelfRight = true,
            Spin = (sled, t) => Turn(-sled.right, x => 720f * Mathf.SmoothStep(0f, 1f, x / 1.8f), t)
        };

        static Move CorkscrewMove() => new Move
        {
            Time = 2.2f, Height = t => 4f * Hold(t, 2.2f), SelfRight = true,
            Spin = (sled, t) =>
            {
                Func<float, float> full = x => 360f * Mathf.SmoothStep(0f, 1f, x / 1.65f);
                return Turn(Vector3.up, full, t) + Turn(sled.forward, full, t);
            }
        };

        static Move HelicopterMove() => new Move
        {
            Time = 3f, Height = t => 3f * Hold(t, 3f),
            Spin = (sled, t) => Turn(Vector3.up, x => 1440f * Mathf.SmoothStep(0f, 1f, x / 3f), t)
        };

        static Move PoseMove() => new Move
        {
            Time = 2.5f, Height = t => 2f * Hold(t, 2.5f),
            Spin = (sled, t) => Turn(-sled.right, x => 50f * Hold(x, 2.5f), t)
        };

        static Move TailSpinMove() => new Move
        {
            Time = 2.5f, Height = t => 2f * Hold(t, 2.5f),
            Spin = (sled, t) => Turn(-sled.right, x => 70f * Hold(x, 2.5f), t)
            + Turn(Vector3.up, x => 720f * Mathf.SmoothStep(0f, 1f, x / 2.5f), t)
        };

        static Move MoonwalkMove() => new Move
        {
            Time = 3f, Drive = -4f,
            Spin = (sled, t) => sled.right * Wave(t, 6f, 2f)
        };

        void StartMoves(params Move[] moves)
        {
            if (noClip || trickSled != null) return;
            var sled = FindSled();
            if (sled == null) return;
            trickSled = sled;
            trickBodies = SledBodies();
            levelUntil = 0f;
            trickSpinLimits = Array.ConvertAll(trickBodies, b => b.maxAngularVelocity);
            foreach (var body in trickBodies) body.maxAngularVelocity = 30f;
            nextMoves.Clear();
            foreach (var move in moves) nextMoves.Enqueue(move);
            NextMove();
        }

        void NextMove()
        {
            trickMove = nextMoves.Dequeue();
            trickStart = Time.fixedTime;
            trickBeat = -1;
            if (trickMove.Launch <= 0f) return;
            foreach (var body in trickBodies)
                if (body != null) body.AddForce(Vector3.up * trickMove.Launch, ForceMode.VelocityChange);
        }

        void TrickStep()
        {
            if (trickSled == null) return;
            var bodies = Array.FindAll(trickBodies, b => b != null && !b.isKinematic);
            float mass = 0f;
            Vector3 centre = Vector3.zero, velocity = Vector3.zero;
            foreach (var body in bodies)
            {
                mass += body.mass;
                centre += body.worldCenterOfMass * body.mass;
                velocity += body.velocity * body.mass;
            }
            float t = Time.fixedTime - trickStart;
            bool done = noClip || t >= trickMove.Time - Time.fixedDeltaTime / 2f;
            if (mass > 0f)
            {
                centre /= mass;
                velocity /= mass;
                if (!done && trickMove.Beat > 0f && (int)(t / trickMove.Beat) != trickBeat)
                {
                    trickBeat = (int)(t / trickMove.Beat);
                    velocity.y = AirFor(trickMove.Beat);
                }
                if (!done && trickMove.Height != null)
                    velocity.y = (trickMove.Height(t + Time.fixedDeltaTime) - trickMove.Height(t)) / Time.fixedDeltaTime;
                if (trickMove.Drive != 0f)
                {
                    var forward = Vector3.ProjectOnPlane(trickSled.forward, Vector3.up).normalized;
                    var glide = done ? Vector3.zero : forward * trickMove.Drive;
                    velocity = new Vector3(glide.x, velocity.y, glide.z);
                }
                var spin = done ? Vector3.zero : trickMove.Spin(trickSled, t);
                if (!done && trickMove.SelfRight && t > trickMove.Time * 0.75f)
                    spin += Vector3.Cross(trickSled.up, Vector3.up) * 6f;
                foreach (var body in bodies)
                {
                    body.angularVelocity = spin;
                    body.velocity = velocity + Vector3.Cross(spin, body.worldCenterOfMass - centre);
                }
            }
            if (!done) return;
            if (!noClip && nextMoves.Count > 0) NextMove();
            else EndMoves();
        }

        void EndMoves()
        {
            for (int i = 0; i < trickBodies.Length; i++)
                if (trickBodies[i] != null) trickBodies[i].maxAngularVelocity = trickSpinLimits[i];
                trickSled = null;
        }
    }
}
