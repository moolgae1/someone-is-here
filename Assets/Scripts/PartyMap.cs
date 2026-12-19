using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    [Serializable]
    public sealed class PartyMap
    {
        public Transform Floor1, Floor2, Sofa, Hoodie, Phone, Fan, CoffeeTable, Pizza;
        public Transform NeonSign, Speaker, NeonSwitch, KitchenCounter, PunchCounter;
        public Transform Stairs_1F, BeerPongTable, PingPongBall, Chalkboard, Chair_1, Chair_2;
        public Transform FrontDoor, BackDoor, Stairs_2F, Closet_2F, DividerWall_Top, DividerWall_Bottom;
        public Transform Desk_2F, Bed_2F, RecordDrawer_2F;

        PartyNpc[] guests;
        readonly List<Rect> obstacles = new();
        readonly List<Vector2> corners = new();
        static Vector2 At(Transform anchor, float x = 0, float y = 0) =>
            (Vector2)anchor.position + new Vector2(x, y);
        public Vector2 Landing1 => At(Stairs_1F, 0, -.98f);
        public Vector2 Landing2 => At(Stairs_2F, 0, -.98f);
        public Vector2 Passage => new((DividerWall_Top.position.x + DividerWall_Bottom.position.x) / 2,
            Floor2.position.y - .30f);

        internal void Initialize(PartyNpc[] actors)
        {
            guests = actors;
            corners.Clear();
            obstacles.Clear();
            foreach (var item in new[] { Sofa, CoffeeTable, Fan, Speaker, KitchenCounter, PunchCounter,
                         BeerPongTable, Chair_1, Chair_2, Chalkboard })
            {
                var bounds = item.GetComponent<SpriteRenderer>().bounds;
                var rect = Rect.MinMaxRect(bounds.min.x - .30f, bounds.min.y - .23f,
                    bounds.max.x + .30f, bounds.max.y + .23f);
                obstacles.Add(rect);
                foreach (float x in new[] { rect.xMin - .05f, rect.xMax + .05f })
                foreach (float y in new[] { rect.yMin - .05f, rect.yMax + .05f })
                    if (y > Floor1.position.y - 4.4f && y < Floor1.position.y + 2.4f)
                        corners.Add(new Vector2(x, y));
            }
            corners.RemoveAll(p => obstacles.Exists(r => r.Contains(p)));
        }

        public bool OnGround(Vector2 point)
        {
            Vector2 local = point - (Vector2)Floor1.position;
            return Mathf.Abs(local.x) <= 8.4f && local.y >= -4.4f && local.y <= 2.4f &&
                   !obstacles.Exists(r => r.Contains(point));
        }

        public bool NearStairs(PartyNpc npc) => npc.Floor == 1 && (npc.Position - Landing1).sqrMagnitude < 5f;
        public bool Outside(PartyNpc npc) => npc.Floor == 1 && npc.Position.x > BackDoor.position.x;
        bool Occupied(Vector2 point, PartyNpc actor)
        {
            foreach (var npc in guests)
                if (npc != actor && ((npc.Target - point).sqrMagnitude < .49f ||
                                     (!npc.Moving && (npc.Position - point).sqrMagnitude < .49f))) return true;
            return false;
        }

        public Transform FreeChair(PartyNpc actor)
        {
            if (!Occupied(At(Chair_1), actor)) return Chair_1;
            return Occupied(At(Chair_2), actor) ? null : Chair_2;
        }

        Vector2 Slot(PartyNpc actor, Vector2 center)
        {
            foreach (float dx in new[] { 0f, -.78f, .78f, -1.56f, 1.56f, -2.34f, 2.34f })
            {
                Vector2 p = center + Vector2.right * dx;
                if (!Occupied(p, actor) && !obstacles.Exists(r => r.Contains(p))) return p;
            }
            return center;
        }

        Vector2 Crowd(PartyNpc actor)
        {
            // Assign each guest to their nearest zone. Array order resolves equal counts.
            Vector2[] zones = { At(Sofa, 0, -1.1f), At(NeonSign, 0, -2.5f), At(KitchenCounter, 0, -1.25f),
                At(BeerPongTable, 0, -1.45f), At(Stairs_1F, -1.65f, -1.8f),
                At(PunchCounter, 0, -1.2f), At(Chair_1, .6f, 1.1f) };
            int[] counts = new int[zones.Length];
            foreach (var npc in guests)
            {
                if (npc == actor || npc.Floor != 1 || Outside(npc)) continue;
                int nearest = 0;
                for (int i = 1; i < zones.Length; i++)
                    if ((npc.Position - zones[i]).sqrMagnitude < (npc.Position - zones[nearest]).sqrMagnitude)
                        nearest = i;
                counts[nearest]++;
            }
            int winner = 0;
            for (int i = 1; i < zones.Length; i++)
                if (counts[i] > counts[winner]) winner = i;
            return Slot(actor, zones[winner]);
        }

        Vector2 Resolve(PartyNpc npc, Place place) => place switch
        {
            Place.Entrance => At(FrontDoor, .75f),
            Place.Kitchen => Slot(npc, At(KitchenCounter, 0, -1.25f)),
            Place.Pong => Slot(npc, At(BeerPongTable, npc.identity == Guest.Max ? 2.6f : -2.6f, 0)),
            Place.Spectator => Slot(npc, At(BeerPongTable, 2.6f, -.82f)),
            Place.Neon => Slot(npc, At(NeonSign, 0, -2.48f)),
            Place.HoodieThenNeon => Slot(npc, At(Hoodie, 0, -1.2f)),
            Place.Sofa => Slot(npc, At(Sofa, -.25f, -1.10f)),
            Place.Stairs => At(Stairs_1F, -.47f, -1.68f),
            Place.Guard => At(Stairs_1F, .47f, -1.68f),
            Place.Closet => At(Closet_2F, npc.identity == Guest.Dylan ? .44f : -.44f, -1.85f),
            Place.Crowd => Crowd(npc),
            Place.Chair => At(FreeChair(npc)),
            Place.Phone => Slot(npc, At(Phone, -.1f, -.9f)),
            Place.Outside => At(BackDoor, .78f),
            Place.Patrol => At(Stairs_1F, -1.4f, -1.8f),
            Place.DJ => Slot(npc, At(Speaker, 0, -1.38f)),
            Place.Switch => Slot(npc, At(NeonSwitch, 0, -.78f)),
            Place.Pizza => Slot(npc, At(Pizza, 0, -1.05f)),
            Place.Ball => At(PingPongBall),
            Place.Board => At(Chalkboard, 0, .95f),
            _ => npc.Position
        };

        internal void Route(PartyNpc npc, Place place)
        {
            if (place == Place.Here) return;
            var goal = Resolve(npc, place);
            if (goal == npc.Position) return;
            if (place == Place.Closet)
            {
                if (npc.Floor == 1)
                {
                    GroundRoute(npc, npc.Position, Landing1);
                    npc.Waypoint(Landing2, 2);
                    npc.Waypoint(At(Stairs_2F, -1, -3.45f), 2);
                    npc.Waypoint(Passage, 2);
                }
                npc.Waypoint(goal, 2);
                return;
            }
            Vector2 start = npc.Position;
            if (npc.Floor == 2)
            {
                npc.Waypoint(Passage, 2);
                npc.Waypoint(At(Stairs_2F, -1, -3.45f), 2);
                npc.Waypoint(Landing2, 2);
                npc.Waypoint(Landing1, 1);
                start = Landing1;
            }
            if (Outside(npc))
            {
                start = At(BackDoor, -.6f);
                npc.Waypoint(start, 1);
            }
            if (place == Place.Outside) GroundRoute(npc, start, At(BackDoor, -.6f));
            else GroundRoute(npc, start, goal);
            if (place == Place.Outside) npc.Waypoint(goal, 1);
        }

        // Segment/rectangle slab test. A seated guest may leave or enter its own chair.
        static bool Clip(float a, float delta, float min, float max, ref float lo, ref float hi)
        {
            if (Mathf.Abs(delta) < .00001f) return a >= min && a <= max;
            float t1 = (min - a) / delta, t2 = (max - a) / delta;
            lo = Mathf.Max(lo, Mathf.Min(t1, t2));
            hi = Mathf.Min(hi, Mathf.Max(t1, t2));
            return lo <= hi;
        }

        bool Visible(Vector2 a, Vector2 b)
        {
            foreach (var r in obstacles)
            {
                if (r.Contains(a) || r.Contains(b)) continue;
                float lo = 0, hi = 1;
                if (Clip(a.x, b.x-a.x, r.xMin, r.xMax, ref lo, ref hi) &&
                    Clip(a.y, b.y-a.y, r.yMin, r.yMax, ref lo, ref hi)) return false;
            }
            return true;
        }

        // Dijkstra on the visibility graph of expanded furniture corners and the two endpoints.
        void GroundRoute(PartyNpc npc, Vector2 start, Vector2 goal)
        {
            if (Visible(start, goal)) { npc.Waypoint(goal, 1); return; }
            var points = new List<Vector2>(corners) { start, goal };
            int n = points.Count;
            var cost = new float[n];
            var previous = new int[n];
            var visited = new bool[n];
            Array.Fill(cost, float.PositiveInfinity);
            cost[n-2] = 0;
            while (true)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!visited[i] && !float.IsInfinity(cost[i]) && (u < 0 || cost[i] < cost[u])) u = i;
                if (u < 0) throw new InvalidOperationException($"No walkable route from {start} to {goal}");
                if (u == n-1) break;
                visited[u] = true;
                for (int v = 0; v < n; v++)
                {
                    if (visited[v]) continue;
                    float via = cost[u] + Vector2.Distance(points[u], points[v]);
                    if (via >= cost[v] || !Visible(points[u], points[v])) continue;
                    previous[v] = u;
                    cost[v] = via;
                }
            }
            var route = new Stack<Vector2>();
            for (int i = n-1; i != n-2; i = previous[i]) route.Push(points[i]);
            foreach (var point in route) npc.Waypoint(point, 1);
        }
    }
}
