using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Zero-allocation XZ obstacle collision, sliding, and projectile ray/sphere-cast helpers.
    /// Designed for WebGL performance without runtime NavMesh rebaking.
    /// </summary>
    public static class ObstacleCollisionHelper
    {
        private static readonly Collider[] OverlapBuffer = new Collider[12];
        private const float AgentProbeY = 0.7f;
        private const float ProjectileCastY = 0.8f;

        /// <summary>
        /// Resolves XZ overlap against colliders in <paramref name="obstacleMask"/>.
        /// Returns true if any overlap was resolved, outputting the average push normal and first obstacle center.
        /// </summary>
        public static bool ResolveOverlapXZ(
            ref Vector3 pos,
            float radius,
            int obstacleMask,
            out Vector3 averageNormal,
            out Vector3 firstObstacleCenter)
        {
            averageNormal = Vector3.zero;
            firstObstacleCenter = pos;
            if (obstacleMask == 0 || radius <= 0.0001f) return false;

            bool anyHit = false;
            Vector3 normalSum = Vector3.zero;

            for (int iter = 0; iter < 2; iter++)
            {
                Vector3 probe = new Vector3(pos.x, AgentProbeY, pos.z);
                int count = Physics.OverlapSphereNonAlloc(probe, radius, OverlapBuffer, obstacleMask, QueryTriggerInteraction.Ignore);
                if (count == 0) break;

                bool iterHit = false;
                for (int i = 0; i < count; i++)
                {
                    Collider col = OverlapBuffer[i];
                    if (col == null) continue;

                    if (!anyHit)
                    {
                        firstObstacleCenter = col.bounds.center;
                    }

                    Vector3 closest = col.ClosestPoint(probe);
                    Vector3 delta = pos - closest;
                    delta.y = 0f;
                    float dist = delta.magnitude;

                    if (dist < radius && dist > 0.0001f)
                    {
                        Vector3 n = delta / dist;
                        pos += n * (radius - dist);
                        normalSum += n;
                        anyHit = true;
                        iterHit = true;
                    }
                    else if (dist <= 0.0001f)
                    {
                        Vector3 centerPush = pos - col.bounds.center;
                        centerPush.y = 0f;
                        Vector3 n = centerPush.sqrMagnitude > 0.0001f ? centerPush.normalized : Vector3.forward;
                        pos += n * (radius * 0.5f);
                        normalSum += n;
                        anyHit = true;
                        iterHit = true;
                    }
                }

                if (!iterHit) break;
            }

            if (anyHit && normalSum.sqrMagnitude > 0.0001f)
            {
                averageNormal = normalSum.normalized;
            }

            return anyHit;
        }

        /// <summary>
        /// Pushes a position out of any overlapping obstacles in XZ.
        /// </summary>
        public static void PushOutOfObstacles(ref Vector3 pos, float radius, int obstacleMask)
        {
            ResolveOverlapXZ(ref pos, radius, obstacleMask, out _, out _);
        }

        /// <summary>
        /// Moves an agent in XZ and slides smoothly along obstacle surfaces without stalling head-on.
        /// </summary>
        public static Vector3 MoveAndSlideXZ(
            Vector3 currentPos,
            Vector3 desiredVel,
            float moveSpeed,
            float radius,
            int obstacleMask,
            float dt,
            ref float slideSign,
            ref float slideMemoryTimer,
            int tieBreakerId)
        {
            slideMemoryTimer = Mathf.Max(0f, slideMemoryTimer - dt);
            Vector3 nextPos = currentPos + desiredVel * dt;
            if (obstacleMask == 0) return nextPos;

            bool hit = ResolveOverlapXZ(ref nextPos, radius, obstacleMask, out Vector3 hitNormal, out Vector3 obsCenter);
            if (hit && desiredVel.sqrMagnitude > 0.0001f && hitNormal.sqrMagnitude > 0.0001f)
            {
                Vector3 desiredDir = desiredVel.normalized;
                if (Vector3.Dot(desiredDir, hitNormal) < -0.15f)
                {
                    Vector3 tangentR = new Vector3(-hitNormal.z, 0f, hitNormal.x);
                    if (slideMemoryTimer <= 0f || slideSign == 0f)
                    {
                        float dirDot = Vector3.Dot(desiredDir, tangentR);
                        if (Mathf.Abs(dirDot) > 0.08f)
                        {
                            slideSign = dirDot >= 0f ? 1f : -1f;
                        }
                        else
                        {
                            float centerDot = Vector3.Dot(currentPos - obsCenter, tangentR);
                            if (Mathf.Abs(centerDot) > 0.05f)
                            {
                                slideSign = centerDot >= 0f ? 1f : -1f;
                            }
                            else
                            {
                                slideSign = (tieBreakerId & 1) == 0 ? 1f : -1f;
                            }
                        }
                    }

                    slideMemoryTimer = 0.6f;
                    Vector3 tangent = tangentR * slideSign;
                    Vector3 slideVel = desiredVel - hitNormal * Vector3.Dot(desiredVel, hitNormal);
                    float minSlide = Mathf.Max(moveSpeed, desiredVel.magnitude) * 0.85f;
                    if (Vector3.Dot(slideVel, tangent) < minSlide)
                    {
                        slideVel = tangent * minSlide;
                    }

                    nextPos = currentPos + slideVel * dt;
                    ResolveOverlapXZ(ref nextPos, radius, obstacleMask, out _, out _);
                }
            }

            return nextPos;
        }

        /// <summary>
        /// Checks whether a projectile segment from <paramref name="prevPos"/> to <paramref name="nextPos"/>
        /// intersects any obstacle collider in <paramref name="obstacleMask"/>.
        /// </summary>
        public static bool TryCastObstacleSegment(
            Vector3 prevPos,
            Vector3 nextPos,
            float castRadius,
            int obstacleMask,
            bool checkOriginOverlap,
            out RaycastHit hit,
            out Collider overlapCollider)
        {
            hit = default;
            overlapCollider = null;
            if (obstacleMask == 0) return false;

            Vector3 origin = new Vector3(prevPos.x, ProjectileCastY, prevPos.z);
            Vector3 target = new Vector3(nextPos.x, ProjectileCastY, nextPos.z);

            if (checkOriginOverlap)
            {
                int count = Physics.OverlapSphereNonAlloc(
                    origin,
                    Mathf.Max(0.1f, castRadius * 0.75f),
                    OverlapBuffer,
                    obstacleMask,
                    QueryTriggerInteraction.Ignore);

                if (count > 0 && OverlapBuffer[0] != null)
                {
                    overlapCollider = OverlapBuffer[0];
                    hit.point = new Vector3(prevPos.x, prevPos.y, prevPos.z);
                    return true;
                }
            }

            Vector3 delta = target - origin;
            float dist = delta.magnitude;
            if (dist > 0.0001f)
            {
                if (Physics.SphereCast(origin, castRadius, delta / dist, out hit, dist, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    hit.point = new Vector3(hit.point.x, prevPos.y, hit.point.z);
                    overlapCollider = hit.collider;
                    return true;
                }
            }

            return false;
        }
    }
}
