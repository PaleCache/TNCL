using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        const float WaterTopSpeed = 25f, WaterAccel = 10f, WaterTurn = 1.2f;

        bool waterOn, waterFailed, riding;
        float waterFindAt, normalDrownTime;
        Component waterSled;
        Collider[] waterColliders;
        Rigidbody[] waterBodies;

        void ToggleWater()
        {
            RestoreDrowning();
            waterOn = !waterOn;
            waterFailed = false;
            waterFindAt = 0f;
        }

        void RestoreDrowning()
        {
            if (waterSled != null) FieldIn(waterSled.GetType(), "drowningTime")?.SetValue(waterSled, normalDrownTime);
            waterSled = null;
            riding = false;
        }

        
        void FindWaterSled()
        {
            if (Time.unscaledTime < waterFindAt) return;
            waterFindAt = Time.unscaledTime + 1f;
            var sled = FindSled();
            var controller = sled == null ? null : sled.GetComponent("SnowmobileController");
            if (controller != waterSled)
            {
                RestoreDrowning();
                if (controller == null) return;
                waterSled = controller;
                var time = FieldIn(controller.GetType(), "drowningTime");
                normalDrownTime = (float)time.GetValue(controller);
                time.SetValue(controller, float.MaxValue);
            }
            if (sled == null) return;
            waterColliders = sled.root.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
            waterBodies = SledBodies();
        }

     
        bool WaterHeight(Vector3 at, out float height)
        {
            height = 0f;
            var ground = FieldIn(waterSled.GetType(), "ILDHDLDGCAK")?.GetValue(waterSled);
            if (ground == null) return false;
            var query = ground.GetType().GetMethod("GetClosestPoint", Fields);
            var args = new object[] { at.x, at.z, null };
            query.Invoke(ground, args);
            if (Convert.ToInt32(Get(args[2], "GIKBGMKNMFA")) != 1) return false; 
            height = (float)Get(args[2], "JOHHLPNAGPD");
            return true;
        }

        void WaterStep()
        {
            if (!waterOn || waterFailed) return;
            try
            {
                FindWaterSled();
                riding = false;
                if (waterSled == null || noClip || trickSled != null) return;
                var sled = waterSled.transform;
                if (!WaterHeight(sled.position, out float surface)) return;

                float bottom = float.MaxValue;
                foreach (var c in waterColliders)
                    if (c != null && c.enabled) bottom = Mathf.Min(bottom, c.bounds.min.y);
                float depth = surface - bottom;
                if (bottom == float.MaxValue || depth < -0.1f) return; 
                riding = true;

                var bodies = Array.FindAll(waterBodies, b => b != null && !b.isKinematic);
                float mass = 0f;
                Vector3 centre = Vector3.zero, velocity = Vector3.zero, spin = Vector3.zero;
                foreach (var body in bodies)
                {
                    mass += body.mass;
                    centre += body.worldCenterOfMass * body.mass;
                    velocity += body.velocity * body.mass;
                    spin += body.angularVelocity * body.mass;
                }
                if (mass <= 0f) return;
                centre /= mass;
                velocity /= mass;
                spin /= mass;

              
                var input = FieldIn(waterSled.GetType(), "GJKCDNOBELI").GetValue(waterSled);
                float throttle = Mathf.Clamp01(Convert.ToSingle(Get(input, "AINANLMJJDH")));
                float steer = Mathf.Clamp(Convert.ToSingle(Get(input, "COCCDDFMKIL")), -1f, 1f);

                var forward = Vector3.ProjectOnPlane(sled.forward, Vector3.up).normalized;
                var side = Vector3.Cross(Vector3.up, forward);
                float speed = Vector3.Dot(velocity, forward);
                float target = throttle > 0.05f ? throttle * WaterTopSpeed : 0f;
                speed = Mathf.MoveTowards(speed, target, (throttle > 0.05f ? WaterAccel : 3f) * Time.fixedDeltaTime);
                float slide = Mathf.MoveTowards(Vector3.Dot(velocity, side), 0f, 15f * Time.fixedDeltaTime);
                float lift = Mathf.Max(velocity.y, Mathf.Clamp(depth * 8f, 0f, 3f));
                var move = forward * speed + side * slide + Vector3.up * lift;

                var turn = Vector3.up * (steer * WaterTurn) + Vector3.Cross(sled.up, Vector3.up) * 4f; 
                spin = Vector3.Lerp(spin, turn, 0.2f);
                foreach (var body in bodies)
                {
                    body.angularVelocity = spin;
                    body.velocity = move + Vector3.Cross(spin, body.worldCenterOfMass - centre);
                }
            }
            catch (Exception e)
            {
                waterFailed = true;
                RestoreDrowning();
                LoggerInstance.Warning($"Drive on water failed: {e}");
            }
        }
    }
}
