using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    [Serializable]
    public sealed class PartyMap
    {
        public Transform Floor1, Floor2, Sofa, Hoodie, Phone, Fan, FanWings, CoffeeTable, Pizza;
        public Transform NeonSign, Speaker, NeonSwitch, KitchenCounter, PunchCounter;
        public Transform Fridge, DrinkTable, CornerPlant, Bottle, FloorLamp, Palm, RubberPlant, Monstera;
        public Transform Stairs_1F, BeerPongTable, PingPongBall, PingPongBallAnchor, Chalkboard, Chair_1, Chair_2;
        public Transform FrontDoor, Window, Hanger, Blanket, SpareHanger, FridgeGapAnchor;
        public Transform Stairs_2F, Closet_2F, DividerWall_Top, DividerWall_Bottom;
        public Transform Desk_2F, Bed_2F, Nightstand, HallCabinet, RecordDrawer_2F;
        public Transform BedsidePlant, RecordConsole, HallSideboard, LaundryBasket;

        // Created at run time by PartyRoomProps: the TV in front of the sofa and the spot on the
        // floor beside the table where the red cup and Noah's headphones sit.
        [System.NonSerialized] public Transform Tv, CupSpot;

        public void AddFurniture(Transform item) => Register(Floor1, downstairs, item);

        public Transform InteractionAnchor(string field) => field switch
        {
            nameof(Fan) => Fan, nameof(Speaker) => Speaker, nameof(PunchCounter) => Bottle ? Bottle : PunchCounter,
            nameof(Bottle) => Bottle, nameof(PingPongBallAnchor) => PingPongBallAnchor,
            nameof(NeonSwitch) => NeonSwitch, nameof(NeonSign) => NeonSign, nameof(Chalkboard) => Chalkboard,
            nameof(PingPongBall) => PingPongBall, nameof(Phone) => Phone,
            nameof(RecordDrawer_2F) => RecordDrawer_2F, nameof(Closet_2F) => Closet_2F,
            nameof(Hoodie) => Hoodie, nameof(KitchenCounter) => KitchenCounter,
            nameof(Stairs_1F) => Stairs_1F, nameof(FrontDoor) => FrontDoor,
            nameof(Window) => Window, nameof(Hanger) => Hanger, nameof(Blanket) => Blanket,
            nameof(Fridge) => Fridge, nameof(FridgeGapAnchor) => FridgeGapAnchor,
            nameof(Nightstand) => Nightstand, nameof(SpareHanger) => SpareHanger,
            nameof(HallCabinet) => HallCabinet,
            nameof(Sofa) => Sofa,
            _ => throw new ArgumentException($"알 수 없는 상호작용 위치입니다. {field}")
        };

        PartyNpc[] guests;
        readonly List<Rect> obstacles = new();
        readonly List<Vector2> downstairs = new(), upstairs = new();
        Rect sofaBounds;
        float clearance;
        static Vector2 At(Transform anchor, float x = 0, float y = 0) =>
            (Vector2)anchor.position + new Vector2(x, y);
        public Vector2 Landing1 => At(Stairs_1F, 0, -1.68f);
        public Vector2 Landing2 => At(Stairs_2F, 0, -1.83f);
        public Vector3 FridgeGap => FridgeGapAnchor.position;
        public Vector2 Passage => new((DividerWall_Top.position.x + DividerWall_Bottom.position.x) / 2,
            Floor2.position.y - .30f);

        internal void Initialize(PartyNpc[] actors, float characterScale)
        {
            guests = actors;
            // Walking frames are up to 25 pixels wide at 40 pixels per unit.
            clearance = Mathf.Max(.36f, .32f * characterScale);
            obstacles.Clear();
            downstairs.Clear();
            upstairs.Clear();
            Register(Floor1, downstairs, Sofa, CoffeeTable, Fan, Speaker, PunchCounter, Fridge,
                BeerPongTable, DrinkTable, CornerPlant, Pizza, Chalkboard, FloorLamp, Palm, RubberPlant, Monstera);
            Register(Floor2, upstairs, Bed_2F, Nightstand, BedsidePlant, HallCabinet, Closet_2F, Desk_2F,
                RecordConsole, HallSideboard, LaundryBasket, DividerWall_Top, DividerWall_Bottom);
        }

        void Register(Transform floor, List<Vector2> corners, params Transform[] items)
        {
            foreach (var item in items)
            {
                if (!item) continue;
                if (!item.TryGetComponent<SpriteRenderer>(out var sprite) || !sprite.sprite) continue;
                Vector2 min = sprite.bounds.min, max = sprite.bounds.max;
                // Character transforms are at the torso. The foot pivot is 0.53 units below it.
                var rect = Rect.MinMaxRect(min.x - clearance, min.y - .22f, max.x + clearance, max.y + .63f);
                if (item == Sofa) sofaBounds = rect;
                obstacles.Add(rect);
                foreach (float x in new[] { rect.xMin - .055f, rect.xMax + .055f })
                foreach (float y in new[] { rect.yMin - .055f, rect.yMax + .055f })
                    if (Mathf.Abs(x - floor.position.x) < 8.2f &&
                        y > floor.position.y - 4.38f && y < floor.position.y + 2.45f)
                        corners.Add(new Vector2(x, y));
            }
            corners.RemoveAll(p => obstacles.Exists(r => r.Contains(p)));
        }

        public bool Outside(PartyNpc npc) => npc.Floor == 1 && npc.Position.y < FrontDoor.position.y &&
            Mathf.Abs(npc.Position.x - FrontDoor.position.x) <= 1.1f;

        // Interaction anchors can sit on furniture. Walk to the accessible edge on that side.
        Vector2 Approach(Vector2 point, bool above)
        {
            foreach (var rect in obstacles)
                if (rect.Contains(point)) point.y = above ? rect.yMax + .07f : rect.yMin - .07f;
            return point;
        }

        Vector2 Doorstep => At(FrontDoor, 0, .61f);

        bool Occupied(Vector2 point, PartyNpc actor)
        {
            foreach (var npc in guests)
                if (npc != actor && ((npc.Target - point).sqrMagnitude < 4 * clearance * clearance ||
                                     (!npc.Moving && (npc.Position - point).sqrMagnitude < 4 * clearance * clearance))) return true;
            return false;
        }

        Vector2 Slot(PartyNpc actor, Vector2 center)
        {
            foreach (int i in new[] { 0, -1, 1, -2, 2, -3, 3 })
            {
                Vector2 p = center + Vector2.right * (i * (2 * clearance + .05f));
                if (Mathf.Abs(p.x - Floor1.position.x) < 8.1f && !Occupied(p, actor) &&
                    !obstacles.Exists(r => r.Contains(p))) return p;
            }
            return center;
        }

        Vector2 NearestSeat(PartyNpc npc)
        {
            var best = Slot(npc, At(Sofa, -.25f, -1.60f));
            foreach (var chair in new[] { Chair_1, Chair_2 })
            {
                var seat = Approach(At(chair), above: true);
                if (!Occupied(seat, npc) && (seat - npc.Position).sqrMagnitude < (best - npc.Position).sqrMagnitude)
                    best = seat;
            }
            return best;
        }

        Vector2 Resolve(PartyNpc npc, Place place) => place switch
        {
            // Jamie watches from the left of the table, away from the front door.
            Place.Hall => At(BeerPongTable, -2.96f, -.45f),
            Place.Kitchen => Approach(At(KitchenCounter, 0, -1.60f), above: false),
            Place.Fridge => At(FridgeGapAnchor, 0, -.55f),
            Place.TableSide => At(BeerPongTable, 3.55f, .64f),
            Place.TableEdge => At(BeerPongTable, 2.81f, 1.07f),
            Place.Neon => Approach(At(NeonSign, npc.identity switch
                { Guest.Jamie => -1.14f, Guest.Max => 1.14f, _ => 0 }, -1.60f), above: false),
            Place.Sofa when npc.identity == Guest.Noah => At(Sofa, -.25f, -.70f),
            Place.SofaSide => At(Sofa, 1.05f, -1.25f),
            Place.Hanger => At(Hanger, 0, -2.59f),
            Place.SpareHanger => At(SpareHanger, .60f, .47f),
            Place.Window => At(Window, -.45f, -1.75f),
            Place.Fan => At(Fan, 1.3f, -.3f),
            Place.Cup => At(SpareHanger, .60f, .47f),
            // Between the rug and the TV, facing the screen.
            Place.Tv => Tv ? At(Tv, 0, 1.45f) : At(Sofa, 0, -1.9f),
            // The side table by the stairs wall where wet headphones are left to dry.
            Place.Bar => At(CoffeeTable, -.3f, 2.05f),
            Place.Sofa or Place.Hoodie => Approach(At(Hoodie, 0, -1.48f), above: false),
            Place.Stairs => Landing1,
            Place.Waiting => At(Stairs_1F, -.45f, -2.36f),
            Place.Guard => At(Stairs_1F, .47f, -2.05f),
            Place.PhotoEdge => At(Stairs_1F, -.45f, -1.93f),
            Place.Rest when npc.identity == Guest.Jamie => At(Sofa, 0, -.57f),
            Place.Rest => NearestSeat(npc),
            Place.Bedroom => At(Bed_2F, 2.40f, -.6f),
            Place.Nightstand => At(Nightstand, 0, -1.38f),
            Place.UpstairsLanding => Landing2,
            Place.Closet => At(Closet_2F, npc.identity == Guest.Dylan ? .44f : -.44f, -1.85f),
            Place.Hallway when npc.identity == Guest.Dylan => At(HallCabinet, .25f, -1.48f),
            Place.Hallway => At(Stairs_2F, -1.45f, -3.19f),
            Place.Phone => Approach(At(Phone, -.28f, -1.35f), above: false),
            Place.Outside => At(FrontDoor, 0, -2.10f),
            Place.FrontDoor => Doorstep,
            Place.DJ => Approach(At(Speaker, 0, -1.72f), above: true),
            Place.Switch => Approach(At(NeonSwitch, 0, -1.60f), above: false),
            Place.Board => At(Chalkboard, 1.47f, .15f),
            _ => npc.Position
        };

        internal void Route(PartyNpc npc, Place place, PartyState state)
        {
            if (place == Place.Here) return;
            var goal = Resolve(npc, place);
            if (place == Place.Pong)
            {
                var player = (PongPlayer)npc.identity;
                goal = player == state.First ? At(BeerPongTable, -2.96f, .64f) :
                       player == state.SecondPlayer ? At(BeerPongTable, 3.55f, .64f) :
                       At(BeerPongTable, 0, 1.89f); // Max referees from the far edge.
            }
            if (goal == npc.Position) return;
            int level = place is Place.Closet or Place.Bedroom or Place.Hallway or Place.Nightstand or Place.UpstairsLanding ? 2 : 1;
            Vector2 start = npc.Position;
            // Reach the sofa and the window behind it from the front edge of the seat.
            if (sofaBounds.Contains(start))
            {
                start = new Vector2(start.x, sofaBounds.yMin - .07f);
                npc.Waypoint(start, 1);
            }
            if (Outside(npc))
            {
                start = Doorstep;
                npc.Waypoint(start, 1);
            }
            if (npc.Floor != level)
            {
                WalkFloor(npc, start, npc.Floor == 1 ? Landing1 : Landing2, npc.Floor);
                start = level == 1 ? Landing1 : Landing2;
                npc.Waypoint(start, level);
            }

            Vector2 approach = goal;
            if (place == Place.Outside) approach = Doorstep;
            else if (sofaBounds.Contains(goal)) approach = new Vector2(goal.x, sofaBounds.yMin - .07f);
            WalkFloor(npc, start, approach, level);
            if (approach != goal) npc.Waypoint(goal, level);
        }

        // All ordinary walking segments, including upstairs, must clear every obstacle.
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
                float lo = 0, hi = 1;
                if (Clip(a.x, b.x-a.x, r.xMin, r.xMax, ref lo, ref hi) &&
                    Clip(a.y, b.y-a.y, r.yMin, r.yMax, ref lo, ref hi)) return false;
            }
            return true;
        }

        // Dijkstra on the visibility graph of expanded furniture corners and the two endpoints.
        // A missing route must never stop the night: endpoints inside furniture are stepped out to its
        // nearest edge, and if there is still no way round, the guest walks straight there.
        void WalkFloor(PartyNpc npc, Vector2 start, Vector2 goal, int level)
        {
            Vector2 from = Free(start), to = Free(goal);
            if (from != start) npc.Waypoint(from, level);
            if (!Walk(npc, from, to, level))
            {
                Debug.LogWarning($"No walkable route from {start} to {goal}. Walking straight.");
                npc.Waypoint(goal, level);
            }
            else if (to != goal) npc.Waypoint(goal, level);
        }

        Vector2 Free(Vector2 point)
        {
            for (int pass = 0; pass < 4; pass++)
            {
                int index = obstacles.FindIndex(r => r.Contains(point));
                if (index < 0) break;
                var r = obstacles[index];
                float left = point.x - r.xMin, right = r.xMax - point.x, down = point.y - r.yMin, up = r.yMax - point.y;
                float nearest = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                if (nearest == down) point.y = r.yMin - .07f;
                else if (nearest == up) point.y = r.yMax + .07f;
                else if (nearest == left) point.x = r.xMin - .07f;
                else point.x = r.xMax + .07f;
            }
            return point;
        }

        bool Walk(PartyNpc npc, Vector2 start, Vector2 goal, int level)
        {
            if (Visible(start, goal)) { npc.Waypoint(goal, level); return true; }
            var points = new List<Vector2>(level == 1 ? downstairs : upstairs) { start, goal };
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
                if (u < 0) return false;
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
            foreach (var point in route) npc.Waypoint(point, level);
            return true;
        }
    }
}
