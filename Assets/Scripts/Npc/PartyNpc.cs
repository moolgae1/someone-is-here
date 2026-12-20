using System.Collections.Generic;
using UnityEngine;

namespace HouseParty
{
    [DisallowMultipleComponent]
    public sealed class PartyNpc : MonoBehaviour
    {
        public Guest identity;
        [SerializeField] string actionId, actionName;
        [SerializeField] int floor = 1;
        public string ActionId => actionId;
        public string RootId => Action?.Parent ?? ActionId;
        public int Floor => floor;
        public bool Moving => segment < path.Count;
        internal float TravelProgress { get; private set; }
        internal float RemainingDistance => length * (1f - TravelProgress);
        internal double UnitsPerMinute => Moving && endTime > startTime ? length / (endTime - startTime) : 0;
        public Vector2 Target { get; private set; }
        public Vector2 Position => transform.position;
        public int Until { get; internal set; }
        public string LastLine { get; internal set; }
        internal PartyAction Action { get; private set; }
        internal bool Free => Action == null || Action.Idle;
        internal bool InPong => RootId.Length > 0 && RootId == PartyActions.Data.Actors[(int)identity].MatchAction;
        internal bool NeedsSeat;
        readonly List<(Vector2 point, int floor, float distance)> path = new();
        int segment;
        float length;
        double startTime, endTime;

        void Start() => gameObject.AddComponent<PartySprite>();

        internal void ResetActor()
        {
            floor = 1;
            LastLine = null;
            ClearAction();
        }

        internal void ClearAction()
        {
            StopWalking();
            Action = null;
            actionId = actionName = "";
            Until = 0;
            NeedsSeat = false;
        }

        internal void Select(PartyAction row)
        {
            ClearAction();
            Action = row;
            actionId = row.Id;
            actionName = row.Title;
        }

        // Cinematics place a guest directly, on either floor.
        internal void Teleport(Vector2 point, int level)
        {
            StopWalking();
            floor = level;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
            Target = point;
        }

        internal void StopWalking()
        {
            path.Clear();
            segment = 0;
            Target = Position;
            length = 0;
            TravelProgress = 0;
        }

        internal void Waypoint(Vector2 point, int level)
        {
            if (path.Count == 0) path.Add((Position, floor, 0));
            var last = path[^1];
            // A stair portal changes floor without walking across the gap between backgrounds.
            if (last.floor == level) length += Vector2.Distance(last.point, point);
            path.Add((point, level, length));
            Target = point;
        }

        internal void Travel(double start, double end)
        {
            startTime = start;
            endTime = end;
            segment = 1;
            Walk(start);
        }

        internal void Walk(double time)
        {
            if (!Moving) return;
            TravelProgress = time >= endTime ? 1f : (float)((time - startTime) / (endTime - startTime));
            float distance = length * TravelProgress;
            while (segment < path.Count && path[segment].distance <= distance) segment++;
            var previous = path[segment - 1];
            Vector2 point = previous.point;
            if (Moving)
            {
                var next = path[segment];
                point = Vector2.Lerp(previous.point, next.point,
                    (distance - previous.distance) / (next.distance - previous.distance));
            }
            floor = previous.floor;
            transform.position = new Vector3(point.x, point.y, transform.position.z);
        }
    }
}
