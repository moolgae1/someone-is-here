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
        public Vector2 Target { get; private set; }
        public Vector2 Position => transform.position;
        public int Until { get; internal set; }
        public string LastLine { get; internal set; }
        internal PartyAction Action { get; private set; }
        internal bool Free => Action == null || Action.Idle;
        internal bool InPong => RootId is "M01" or "J20" or "D20" or "N20" or "S40";
        internal bool NeedsSeat;
        readonly List<(Vector2 point, int floor, float distance)> path = new();
        int segment;
        float length;
        double startTime, endTime;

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

        internal void StopWalking()
        {
            path.Clear();
            segment = 0;
            Target = Position;
            length = 0;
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
            float distance = time >= endTime ? length : length * (float)((time - startTime) / (endTime - startTime));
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
